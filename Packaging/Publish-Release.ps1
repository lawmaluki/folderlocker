param([ValidateSet('Stage','Publish')][string]$Mode='Stage', [string]$Version='0.2.0-preview.5')
$ErrorActionPreference='Stop'
$repository='lawmaluki/folderlocker'
$version=$Version
$tag='v'+$version
$root=Split-Path -Parent $PSScriptRoot
$artifactRoot=Join-Path $root 'artifacts\installer'
$releaseDirectory=Join-Path $artifactRoot ('release\'+$tag)
$statePath=Join-Path $artifactRoot ('github-release-state-'+$tag+'.json')
$buildManifest=Get-Content -LiteralPath (Join-Path $releaseDirectory 'BUILD-MANIFEST.json') -Raw|ConvertFrom-Json
$commit=$buildManifest.sourceCommit
$credential=@{}; $headers=@{}
function Api([string]$Method,[string]$Path,$Data=$null) {
    $options=@{Method=$Method;Uri=('https://api.github.com/repos/'+$repository+$Path);Headers=$headers;TimeoutSec=120}
    if($null -ne $Data){$options.Body=[Text.Encoding]::UTF8.GetBytes(($Data|ConvertTo-Json -Depth 12));$options.ContentType='application/json'}
    $response=Invoke-RestMethod @options
    if($response -is [Array]) { foreach($item in $response){$item} } else { $response }
}
function Verify-Assets($Release,$Expected) {
    $assets=@(Api 'Get' ('/releases/'+$Release.id+'/assets?per_page=100'))
    if($assets.Count -ne $Expected.Count){throw 'Release asset count differs from the prepared asset set.'}
    foreach($expectedFile in $Expected) {
        $remote=@($assets|Where-Object {$_.name -eq $expectedFile.name})
        if($remote.Count -ne 1 -or $remote[0].state -ne 'uploaded' -or $remote[0].size -ne $expectedFile.bytes){throw ('Release asset metadata differs: '+$expectedFile.name)}
        if($remote[0].digest) {
            if($remote[0].digest -ne ('sha256:'+$expectedFile.sha256)){throw ('Remote asset digest differs: '+$expectedFile.name)}
        } else {
            $download=Join-Path $releaseDirectory ('verify-'+$expectedFile.name)
            $downloadHeaders=$headers.Clone();$downloadHeaders.Accept='application/octet-stream'
            Invoke-WebRequest -Uri $remote[0].url -Headers $downloadHeaders -OutFile $download -TimeoutSec 600 -UseBasicParsing
            if((Get-FileHash -LiteralPath $download).Hash -ne $expectedFile.sha256){throw ('Downloaded asset hash differs: '+$expectedFile.name)}
            Remove-Item -LiteralPath $download
        }
    }
    return $assets
}
try {
    $env:GIT_TERMINAL_PROMPT='0'
    $credentialLines="protocol=https`nhost=github.com`n`n"|git credential fill
    if($LASTEXITCODE -ne 0){throw 'GitHub authentication is unavailable.'}
    foreach($line in $credentialLines){$pair=$line-split '=',2;if($pair.Length -eq 2){$credential[$pair[0]]=$pair[1]}}
    if(-not $credential['password']){throw 'No token returned by the existing Git credential helper.'}
    $headers=@{Authorization=('Bearer '+$credential['password']);Accept='application/vnd.github+json';'X-GitHub-Api-Version'='2022-11-28';'User-Agent'='Folden-Release-Publisher'}
    if($Mode -eq 'Stage') {
        $repo=Api 'Get' ''
        $remoteCommit=Api 'Get' ('/commits/'+$commit)
        if($remoteCommit.sha -ne $commit){throw 'Release commit is not available on GitHub.'}
        $manifest=Get-Content -LiteralPath (Join-Path $releaseDirectory 'BUILD-MANIFEST.json') -Raw|ConvertFrom-Json
        if($manifest.sourceCommit -ne $commit -or $manifest.sourceIncludesUncommittedChanges){throw 'Release manifest must identify the current clean build inputs.'}
        $assetNames=@("Folden-Setup-${version}-win-x64.exe","Folden-Test-Preview-${version}-win-x64.zip",'SHA256SUMS.txt','TESTER-GUIDE.txt','BUILD-MANIFEST.json','INSTALLER-VERIFICATION.txt','Folden-Beginners-Guide.pdf','Folden-Beginners-Guide.docx','KEYBOARD_SHORTCUTS.md',"Folden-Workflow-${version}.mp4",'folden-workflow.vtt')
        $expected=@(foreach($name in $assetNames){$file=Get-Item -LiteralPath (Join-Path $releaseDirectory $name);[ordered]@{name=$name;bytes=$file.Length;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()}})
        $notes=Get-Content -LiteralPath (Join-Path $root ('Packaging\RELEASE-NOTES-'+$version+'.md')) -Raw -Encoding UTF8

        $releases=@(Api 'Get' '/releases?per_page=100')
        $release=$releases|Where-Object {$_.tag_name -eq $tag}|Select-Object -First 1
        if($release -and -not $release.draft){throw 'This tag already has a published release; refusing to replace it.'}
        if(-not $release) {
            $release=Api 'Post' '/releases' @{tag_name=$tag;target_commitish=$commit;name=('Folden '+$version+' - Windows test preview');body=$notes;draft=$true;prerelease=$true;generate_release_notes=$false}
        } elseif($release.target_commitish -ne $commit){throw 'Existing draft targets a different source commit.'}
        $existing=@(Api 'Get' ('/releases/'+$release.id+'/assets?per_page=100'))
        $uploadBase=$release.upload_url-replace '\{\?.*$',''
        if(-not $uploadBase.StartsWith('https://uploads.github.com/repos/'+$repository+'/releases/')){throw 'Unexpected GitHub upload endpoint.'}
        foreach($file in $expected) {
            $prior=@($existing|Where-Object {$_.name -eq $file.name})
            if($prior.Count) {
                if($prior.Count -ne 1 -or $prior[0].size -ne $file.bytes -or $prior[0].digest -ne ('sha256:'+$file.sha256)){throw ('Existing draft asset does not match: '+$file.name)}
                Write-Output ('Verified existing draft asset: '+$file.name);continue
            }
            $uri=$uploadBase+'?name='+[Uri]::EscapeDataString($file.name)
            $uploaded=Invoke-RestMethod -Method Post -Uri $uri -Headers $headers -ContentType 'application/octet-stream' -InFile (Join-Path $releaseDirectory $file.name) -TimeoutSec 600
            if($uploaded.size -ne $file.bytes -or ($uploaded.digest -and $uploaded.digest -ne ('sha256:'+$file.sha256))){throw ('Uploaded asset verification failed: '+$file.name)}
            Write-Output ('Uploaded: '+$file.name)
        }
        $verified=@(Verify-Assets $release $expected)
        [ordered]@{repository=$repository;version=$version;tag=$tag;commit=$commit;releaseId=$release.id;htmlUrl=$release.html_url;repositoryPrivate=$repo.private;assets=$expected}|
            ConvertTo-Json -Depth 8|Set-Content -LiteralPath $statePath -Encoding UTF8
        Write-Output ('Draft ready: '+$release.html_url)
        Write-Output ('Verified assets: '+$verified.Count)
        Write-Output ('Repository private: '+$repo.private)
    } else {
        $state=Get-Content -LiteralPath $statePath -Raw|ConvertFrom-Json
        if($state.repository -ne $repository -or $state.commit -ne $commit -or $state.tag -ne $tag){throw 'Release state differs from the current source.'}
        $release=Api 'Get' ('/releases/'+$state.releaseId)
        $null=Verify-Assets $release @($state.assets)
        if($release.draft){$release=Api 'Patch' ('/releases/'+$state.releaseId) @{draft=$false;prerelease=$true;make_latest='false'}}
        if($release.draft -or -not $release.prerelease){throw 'Release is not a published prerelease.'}
        $ref=Api 'Get' ('/git/ref/tags/'+$tag)
        $tagCommit=$ref.object.sha
        if($ref.object.type -eq 'tag'){$tagObject=Api 'Get' ('/git/tags/'+$tagCommit);$tagCommit=$tagObject.object.sha}
        if($tagCommit -ne $commit){throw 'Published tag does not point to the release source commit.'}
        $assets=@(Verify-Assets $release @($state.assets))
        [ordered]@{releaseUrl=$release.html_url;tag=$tag;commit=$tagCommit;draft=$release.draft;prerelease=$release.prerelease;publishedAt=$release.published_at;assets=@($assets|Select-Object name,size,digest,browser_download_url)}|
            ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $artifactRoot ('published-release-'+$tag+'.json')) -Encoding UTF8
        Write-Output ('Published: '+$release.html_url)
        $assets|Select-Object name,browser_download_url|ConvertTo-Json
    }
} catch {
    $message=$_.Exception.Message
    if($credential['password']){$message=$message.Replace($credential['password'],'[redacted]')}
    throw $message
} finally {$credential.Clear();$headers.Clear();$credentialLines=$null}
