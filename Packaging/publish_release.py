"""Stage and publish the verified Folden test release with streaming uploads."""
import argparse
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import subprocess
import urllib.parse
import urllib.request

REPOSITORY = 'lawmaluki/folderlocker'
ROOT = Path(__file__).resolve().parents[1]
API = 'https://api.github.com/repos/' + REPOSITORY


def sha256(path):
    with path.open('rb') as source:
        return hashlib.file_digest(source, 'sha256').hexdigest()


class StripCrossHostAuth(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        redirected = super().redirect_request(req, fp, code, msg, headers, newurl)
        if redirected and urllib.parse.urlsplit(req.full_url).hostname != urllib.parse.urlsplit(newurl).hostname:
            redirected.remove_header('Authorization')
        return redirected


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--mode', choices=['Stage', 'Publish'], default='Stage')
    parser.add_argument('--version', default='0.2.0-preview.5')
    args = parser.parse_args()
    if not re.fullmatch(r'\d+\.\d+\.\d+(?:-preview\.\d+)?', args.version):
        raise ValueError('Invalid release version')
    tag = 'v' + args.version
    artifacts = ROOT / 'artifacts' / 'installer'
    directory = artifacts / 'release' / tag
    state_path = artifacts / ('github-release-state-' + tag + '.json')
    manifest = json.loads((directory / 'BUILD-MANIFEST.json').read_text(encoding='utf-8-sig'))
    commit = manifest['sourceCommit']
    if manifest['version'] != args.version or manifest['sourceIncludesUncommittedChanges']:
        raise ValueError('Release requires the exact clean build manifest')
    env = dict(os.environ, GIT_TERMINAL_PROMPT='0', GCM_INTERACTIVE='Never')
    credentials = subprocess.run(['git', 'credential', 'fill'], cwd=ROOT,
                                 input='protocol=https\nhost=github.com\n\n', text=True,
                                 capture_output=True, check=True, env=env, timeout=30)
    credential = dict(line.split('=', 1) for line in credentials.stdout.splitlines() if '=' in line)
    token = credential.get('password')
    if not token:
        raise RuntimeError('Existing GitHub authentication is unavailable')
    headers = {'Authorization': 'Bearer ' + token, 'Accept': 'application/vnd.github+json',
               'X-GitHub-Api-Version': '2022-11-28', 'User-Agent': 'Folden-Release-Publisher'}
    opener = urllib.request.build_opener(StripCrossHostAuth())

    def api(method, path, data=None):
        body = json.dumps(data).encode() if data is not None else None
        request_headers = dict(headers)
        if body is not None:
            request_headers['Content-Type'] = 'application/json'
        request = urllib.request.Request(API + path, data=body, headers=request_headers, method=method)
        with opener.open(request, timeout=60) as response:
            return json.load(response)

    def verify_asset(asset, expected):
        if asset['state'] != 'uploaded' or asset['size'] != expected['bytes']:
            raise RuntimeError('Incomplete asset: ' + expected['name'])
        if asset.get('digest'):
            if asset['digest'].lower() != 'sha256:' + expected['sha256']:
                raise RuntimeError('Remote digest differs: ' + expected['name'])
        else:
            binary_headers = dict(headers, Accept='application/octet-stream')
            request = urllib.request.Request(API + '/releases/assets/' + str(asset['id']), headers=binary_headers)
            digest = hashlib.sha256()
            with opener.open(request, timeout=120) as response:
                while chunk := response.read(1024 * 1024):
                    digest.update(chunk)
            if digest.hexdigest() != expected['sha256']:
                raise RuntimeError('Downloaded digest differs: ' + expected['name'])

    def verify_all(release, expected):
        assets = api('GET', '/releases/' + str(release['id']) + '/assets?per_page=100')
        if {a['name'] for a in assets} != {f['name'] for f in expected}:
            raise RuntimeError('Release asset names differ from the reviewed set')
        for file in expected:
            verify_asset(next(a for a in assets if a['name'] == file['name']), file)
        return assets

    if args.mode == 'Stage':
        if api('GET', '/commits/' + commit)['sha'] != commit:
            raise RuntimeError('Build source is not available on GitHub')
        names = [f'Folden-Setup-{args.version}-win-x64.exe',
                 f'Folden-Test-Preview-{args.version}-win-x64.zip', 'SHA256SUMS.txt',
                 'TESTER-GUIDE.txt', 'BUILD-MANIFEST.json', 'INSTALLER-VERIFICATION.txt',
                 'Folden-Beginners-Guide.pdf', 'Folden-Beginners-Guide.docx',
                 'KEYBOARD_SHORTCUTS.md', f'Folden-Workflow-{args.version}.mp4', 'folden-workflow.vtt']
        expected = [dict(name=name, bytes=(directory / name).stat().st_size,
                         sha256=sha256(directory / name)) for name in names]
        releases = api('GET', '/releases?per_page=100')
        release = next((r for r in releases if r['tag_name'] == tag), None)
        if release and not release['draft']:
            raise RuntimeError('Refusing to replace an already-published release')
        if release and release['target_commitish'] != commit:
            raise RuntimeError('Existing draft targets different source')
        if release is None:
            notes = (ROOT / 'Packaging' / ('RELEASE-NOTES-' + args.version + '.md')).read_text(encoding='utf-8')
            release = api('POST', '/releases', dict(tag_name=tag, target_commitish=commit,
                          name='Folden ' + args.version + ' - Windows test preview', body=notes,
                          draft=True, prerelease=True, generate_release_notes=False))
        state = dict(repository=REPOSITORY, version=args.version, tag=tag, commit=commit,
                     releaseId=release['id'], htmlUrl=release['html_url'], assets=expected)
        state_path.write_text(json.dumps(state, indent=2), encoding='utf-8')
        print('Draft: ' + release['html_url'], flush=True)
        existing = api('GET', '/releases/' + str(release['id']) + '/assets?per_page=100')
        for file in expected:
            prior = next((a for a in existing if a['name'] == file['name']), None)
            if prior:
                verify_asset(prior, file)
                print('Verified existing asset: ' + file['name'], flush=True)
                continue
            path = '/repos/' + REPOSITORY + '/releases/' + str(release['id']) + '/assets?name=' + urllib.parse.quote(file['name'])
            connection = http.client.HTTPSConnection('uploads.github.com', timeout=180, blocksize=1024 * 1024)
            try:
                upload_headers = dict(headers, **{'Content-Type': 'application/octet-stream', 'Content-Length': str(file['bytes'])})
                with (directory / file['name']).open('rb') as source:
                    connection.request('POST', path, body=source, headers=upload_headers)
                    response = connection.getresponse()
                    if response.status != 201:
                        raise RuntimeError('GitHub upload returned HTTP ' + str(response.status) + ' for ' + file['name'])
                    asset = json.load(response)
                verify_asset(asset, file)
                print('Uploaded and verified: ' + file['name'], flush=True)
            finally:
                connection.close()
        verify_all(release, expected)
        print('Draft ready: all ' + str(len(expected)) + ' assets verified.', flush=True)
    else:
        state = json.loads(state_path.read_text(encoding='utf-8-sig'))
        if state['repository'] != REPOSITORY or state['commit'] != commit or state['tag'] != tag:
            raise RuntimeError('Saved draft does not match the build')
        release = api('GET', '/releases/' + str(state['releaseId']))
        verify_all(release, state['assets'])
        if release['draft']:
            release = api('PATCH', '/releases/' + str(release['id']), dict(draft=False, prerelease=True, make_latest='false'))
        if release['draft'] or not release['prerelease']:
            raise RuntimeError('Release is not a published prerelease')
        ref = api('GET', '/git/ref/tags/' + tag)
        if ref['object']['type'] == 'tag':
            target = api('GET', '/git/tags/' + ref['object']['sha'])['object']['sha']
        else:
            target = ref['object']['sha']
        if target != commit:
            raise RuntimeError('Published tag differs from the build source')
        assets = verify_all(release, state['assets'])
        result = dict(releaseUrl=release['html_url'], tag=tag, commit=commit,
                      draft=release['draft'], prerelease=release['prerelease'],
                      publishedAt=release['published_at'],
                      assets=[{k: a.get(k) for k in ['name', 'size', 'digest', 'browser_download_url']} for a in assets])
        (artifacts / ('published-release-' + tag + '.json')).write_text(json.dumps(result, indent=2), encoding='utf-8')
        print(json.dumps(result, indent=2), flush=True)


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(type(error).__name__ + ': ' + str(error), flush=True)
        raise SystemExit(1)
