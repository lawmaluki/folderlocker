"""Compose a silent, captioned demo from verified real-control captures.

Dependencies: Pillow and imageio-ffmpeg (install outside the source tree).
Usage: python render_video.py CAPTURE_DIRECTORY OUTPUT_DIRECTORY
"""

import hashlib
import json
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageFilter
import imageio_ffmpeg

CAPTURE, OUTPUT = map(Path, sys.argv[1:])
OUTPUT.mkdir(parents=True, exist_ok=True)
DATA = json.loads((CAPTURE / "capture.json").read_text(encoding="utf-8-sig"))
W, H, FPS = 1600, 1080, 24
BG, PANEL, EDGE = "#10151f", "#1b2433", "#33435a"
INK, MUTED, BLUE, GREEN, AMBER = "#f5f8fc", "#b5c4d9", "#60cdff", "#8dddaf", "#ffd485"
FONT_DIR = Path("C:/Windows/Fonts")


def font(size, bold=False):
    return ImageFont.truetype(str(FONT_DIR / ("segoeuib.ttf" if bold else "segoeui.ttf")), size)


def wrap(draw, text, face, width):
    lines, line = [], ""
    for word in text.split():
        candidate = (line + " " + word).strip()
        if draw.textlength(candidate, font=face) > width and line:
            lines.append(line)
            line = word
        else:
            line = candidate
    return lines + ([line] if line else [])


def text(draw, xy, value, size=22, color=INK, width=330, bold=False, spacing=8):
    x, y = xy
    face = font(size, bold)
    for line in wrap(draw, value, face, width):
        draw.text((x, y), line, font=face, fill=color)
        y += size + spacing
    return y


# name, seconds, headline, caption, sidebar title, sidebar explanation
SCENES = [
    ("01-dashboard", 6, "Your folder. Private while locked.",
     "Choose Lock existing folder and select a local folder. This walkthrough uses only disposable sample files.",
     "Before protection", "The original folder is accessible. Start with test files and an independent backup."),
    ("02-password", 7, "Set a long, unique password.",
     "Use at least 16 characters. Confirm the password, then review and accept the encryption prompt.",
     "Keep it safe", "A forgotten password cannot be reset to recover encrypted files. The demo credential is disposable."),
    ("03-locked", 8, "Locked, after encryption and verification.",
     "Folden verifies the encrypted snapshot before removing the accessible original folder.",
     "What changed?", "The original folder is absent. Keep the complete sibling .folderlock directory: it contains your encrypted vault."),
    ("04-unlock", 6, "Enter your password to unlock.",
     "Use the selected vault, or choose Open vault to select its .folderlock directory. Then choose Unlock.",
     "Password required", "The password field is masked. A padlock shortcut or Explorer command can open the compact workflow too."),
    ("05-open", 8, "Your files return to their original location.",
     "Choose Open files to browse and edit. The demo verified that the restored file hashes match the originals.",
     "While open", "Files are ordinary plaintext, readable by programs running as your Windows user. Close editors before locking."),
    ("06-relocked", 7, "Finished editing? Lock the folder again.",
     "Close editors, then choose Lock folder or press Ctrl+Shift+L. Folden verifies your changes before removing the accessible copy.",
     "Locked again", "No accessible original or working copy remained in this successful demo. Check the app's result after each lock."),
    ("07-removed", 8, "Optional: remove protection completely.",
     "Choose Remove protection and confirm. Files stay accessible after the app closes; the final encrypted backup is retained.",
     "Ordinary folder", "This ends the managed session. Future edits to the ordinary folder are not added to the retained backup."),
    ("08-finish", 7, "Try the Windows test preview.",
     "Download Folden and the beginner guide from GitHub Releases. Press F1 in the app for all keyboard shortcuts. Use disposable files and keep an independent backup.",
     "Preview build", "Windows 11 x64. Unsigned development preview. No independent security audit has been completed."),
]


def scene_image(index):
    name, _, title, caption, side_title, side_body = SCENES[index]
    image = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(image)
    d.rounded_rectangle((40, 30, 80, 70), radius=11, fill=BLUE)
    # Small, geometric padlock brand mark.
    d.arc((51, 38, 68, 58), 180, 360, fill=BG, width=3)
    d.rounded_rectangle((49, 48, 71, 64), radius=3, outline=BG, width=2)
    d.text((94, 34), "Folden", font=font(26, True), fill=INK)
    d.text((1260, 40), "APP WALKTHROUGH", font=font(19, True), fill=BLUE)
    d.text((40, 88), title, font=font(42, True), fill=INK)
    text(d, (42, 145), caption, size=23, color=MUTED, width=1490, spacing=5)

    # Window chrome is editorial; everything inside it is rendered by the app.
    d.rounded_rectangle((36, 218, 1144, 1066), radius=15, fill="#0b0f17", outline=EDGE, width=2)
    d.text((58, 227), "Folden", font=font(16), fill=MUTED)
    d.text((1050, 224), "-    □    ×", font=font(16), fill=MUTED)
    source_name = "01-dashboard" if name == "02-password" else "07-removed" if name == "08-finish" else name
    screenshot = Image.open(CAPTURE / (source_name + ".png")).convert("RGB")
    image.paste(screenshot, (40, 252))
    if name == "02-password":
        region = image.crop((40, 252, 1140, 1062)).filter(ImageFilter.GaussianBlur(3))
        tint = Image.new("RGB", region.size, "#10151f")
        image.paste(Image.blend(region, tint, .55), (40, 252))
        dialog = Image.open(CAPTURE / "02-password.png").convert("RGB")
        x, y = 330, 411
        d.rounded_rectangle((x-2, y-32, x+dialog.width+2, y+dialog.height+2), radius=12, fill="#202020", outline=EDGE, width=2)
        d.text((x+12, y-25), "Protect your folder", font=font(15), fill=MUTED)
        image.paste(dialog, (x, y))

    d = ImageDraw.Draw(image)
    d.rounded_rectangle((1180, 218, 1560, 1066), radius=18, fill=PANEL, outline=EDGE, width=2)
    d.text((1208, 244), f"{index+1:02d} / 08", font=font(21, True), fill=BLUE)
    y = text(d, (1208, 289), side_title, size=29, width=325, bold=True)
    y = text(d, (1208, y+18), side_body, size=23, color=MUTED, width=320, spacing=9)
    d.line((1208, 603, 1532, 603), fill=EDGE, width=2)
    d.text((1208, 628), "SAMPLE FOLDER", font=font(17, True), fill=BLUE)
    original = name in ("01-dashboard", "02-password", "05-open", "07-removed", "08-finish")
    encrypted = name not in ("01-dashboard", "02-password")
    y = text(d, (1208, 671), "Demo files", size=24, bold=True)
    y = text(d, (1208, y+5), "Accessible" if original else "Original absent", size=21, color=AMBER if original else GREEN)
    if original:
        y = text(d, (1224, y+15), "Welcome.txt", size=20, color=MUTED)
        y = text(d, (1224, y+3), "Notes / Checklist.txt", size=20, color=MUTED)
    y += 28
    text(d, (1208, y), "Demo files.folderlock" if encrypted else "No encrypted vault yet", size=22, color=GREEN if encrypted else MUTED, width=320)
    if encrypted:
        text(d, (1208, y+67), "Keep the entire directory.", size=19, color=MUTED, width=320)
    d.line((1208, 932, 1532, 932), fill=EDGE, width=2)
    text(d, (1208, 953), "Actual app renders + verified demo files. Captioned sequence; not a live recording.", size=17, color=MUTED, width=320, spacing=6)
    return image


images = [scene_image(i) for i in range(len(SCENES))]
for i, image in enumerate(images):
    image.save(OUTPUT / f"chapter-{i+1:02d}.png")
images[2].resize((1280, 864), Image.Resampling.LANCZOS).save(OUTPUT / "folden-demo-poster.png", optimize=True)

video = OUTPUT / "Folden-Workflow-0.2.0-preview.5.mp4"
encoder = subprocess.Popen([
    imageio_ffmpeg.get_ffmpeg_exe(), "-hide_banner", "-loglevel", "warning", "-y",
    "-f", "rawvideo", "-pixel_format", "rgb24", "-video_size", f"{W}x{H}", "-framerate", str(FPS), "-i", "-",
    "-an", "-c:v", "libx264", "-preset", "fast", "-crf", "21", "-pix_fmt", "yuv420p",
    "-movflags", "+faststart", "-metadata", "title=Folden: lock, unlock and remove protection",
    "-metadata", "comment=Captioned real-control renders and verified disposable filesystem workflow; not a live recording.", str(video)
], stdin=subprocess.PIPE)
total_frames = sum(scene[1] * FPS for scene in SCENES)
frame_number = 0
for index, base in enumerate(images):
    count = SCENES[index][1] * FPS
    for j in range(count):
        # Brief crossfade, then a steady hold for reading. No accelerated action.
        frame = Image.blend(images[index-1], base, j/10) if index and j < 10 else base.copy()
        draw = ImageDraw.Draw(frame)
        draw.rectangle((0, H-5, W, H), fill=EDGE)
        draw.rectangle((0, H-5, int(W*(frame_number+1)/total_frames), H), fill=BLUE)
        encoder.stdin.write(frame.tobytes())
        frame_number += 1
    print("Rendered chapter", index+1, flush=True)
encoder.stdin.close()
if encoder.wait() != 0:
    raise RuntimeError("Video encoder failed")
decoded_frames, decoded_seconds = imageio_ffmpeg.count_frames_and_secs(str(video))
if decoded_frames != total_frames or abs(decoded_seconds - total_frames/FPS) > .1:
    raise RuntimeError(f"Decoded video duration/frame count mismatch: {decoded_frames}, {decoded_seconds}")

# Compact, silent README preview; the complete MP4 is linked next to it.
gif_frames = [im.resize((800, 540), Image.Resampling.LANCZOS).quantize(colors=96) for im in images]
gif_frames[0].save(OUTPUT / "folden-workflow.gif", save_all=True, append_images=gif_frames[1:],
                   duration=[s[1]*1000 for s in SCENES], loop=0, optimize=True, disposal=2)


def timestamp(seconds, separator="."):
    return f"00:{seconds//60:02d}:{seconds%60:02d}{separator}000"


elapsed, captions = 0, ["WEBVTT", ""]
for scene in SCENES:
    captions += [f"{timestamp(elapsed)} --> {timestamp(elapsed+scene[1])}", scene[2], scene[3], ""]
    elapsed += scene[1]
(OUTPUT / "folden-workflow.vtt").write_text("\n".join(captions), encoding="utf-8")
metadata = {
    "durationSeconds": elapsed, "width": W, "height": H, "fps": FPS, "audio": False,
    "method": DATA["method"], "verification": DATA["verification"],
    "captureAssemblySha256": DATA["assemblySha256"],
    "videoSha256": hashlib.sha256(video.read_bytes()).hexdigest(),
    "decodedFrames": decoded_frames, "decodedSeconds": decoded_seconds,
    "chapters": [{"startSeconds": sum(s[1] for s in SCENES[:i]), "title": s[2]} for i, s in enumerate(SCENES)]
}
(OUTPUT / "video-verification.json").write_text(json.dumps(metadata, indent=2)+"\n", encoding="utf-8")
print(json.dumps(metadata, indent=2))
