# Rebuild the documentation demo

This documentation tool captures the actual Folden application controls in offscreen
windows and runs the production folder encryption code on a fresh disposable
fixture. It does not send desktop input or record the user's screen. It suppresses
the dashboard's startup hooks, so no IPC server or recovery dialog is started.
No production application code is changed to create the demo.

Requirements: Windows 11 x64, .NET 10 SDK with desktop targeting packs, Python 3,
Pillow, imageio-ffmpeg, and the Windows Segoe UI fonts. Install Python dependencies
in a local virtual environment or another ignored directory, not the source tree.

From the repository root:

```powershell
python -m pip install --target .tools/video-python Pillow==13.0.0 imageio-ffmpeg==0.8.2
dotnet run --project Tools/DemoCapture/DemoCapture.csproj -c Release -- artifacts/demo/capture-new
$env:PYTHONPATH = (Join-Path (Get-Location) '.tools/video-python')
python Tools/DemoCapture/render_video.py artifacts/demo/capture-new artifacts/demo/render-new
```

The capture path must not already exist. The tool creates only its own sample
folder; it does not delete or reuse an existing fixture. Its vault ACLs may require
running outside an execution sandbox. There is no need to run as administrator.
Do not point the tool at real data. The fixed demo password is public and must
never protect real files.

Output includes an MP4, GIF, poster, captions, chapter PNGs, capture metadata and
verification metadata. Only the GIF, poster and captions belong in `docs/media/`;
publish the MP4 as a release asset. Keep fixtures and raw capture output under
the ignored `artifacts/` directory. PNGs show actual controls; the renderer adds
editorial chrome and explanations. It does not fabricate a recording of mouse
clicks or elapsed encryption time.

The capture fails if original or edited file hashes do not survive restoration,
if the original remains after locking, or if the final encrypted backup is absent.
Inspect the rendered chapters and decode the finished MP4 before publishing.
This tool uses private dashboard state through reflection to render verified
states without interactive prompts. Update it when those private fields change.
