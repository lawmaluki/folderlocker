"""Generate the app's functional Explorer status glyphs (requires Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw

destination = Path(__file__).resolve().parent.parent / "Folderlock" / "Assets"
for name, color in {"Locked": "#13854a", "Open": "#dc8b0b", "Attention": "#c74332", "Unknown": "#3478be", "Removed": "#6b7280"}.items():
    image = Image.new("RGBA", (256, 256))
    d = ImageDraw.Draw(image)
    d.rounded_rectangle((14, 45, 126, 91), radius=13, fill="#3a91d8")
    d.rounded_rectangle((14, 69, 239, 217), radius=20, fill="#4ba8eb")
    d.rounded_rectangle((14, 88, 239, 218), radius=20, fill="#67baff")
    d.ellipse((112, 107, 255, 250), fill="#f7fbff")
    d.ellipse((120, 115, 247, 242), fill=color)
    if name in ("Locked", "Open", "Removed"):
        if name == "Locked":
            d.arc((162, 140, 205, 190), 180, 360, fill="white", width=10)
        else:
            d.arc((183, 134, 224, 182), 180, 340, fill="white", width=10)
        d.rounded_rectangle((155, 168, 212, 211), radius=9, fill="white")
        d.ellipse((180, 179, 188, 188), fill=color)
        d.line((184, 184, 184, 197), fill=color, width=6)
    elif name == "Attention":
        d.polygon(((184, 139), (221, 207), (147, 207)), fill="white")
        d.line((184, 160, 184, 182), fill=color, width=8)
        d.ellipse((180, 191, 188, 199), fill=color)
    else:
        d.arc((164, 142, 205, 179), 190, 440, fill="white", width=9)
        d.line((191, 176, 183, 184, 183, 188), fill="white", width=9)
        d.ellipse((178, 200, 188, 210), fill="white")
    image.save(destination / f"Folderlock-{name}.ico", sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
    print("Generated", name)
