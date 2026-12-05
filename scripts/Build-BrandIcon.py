"""Regenerate the NexShell Windows icon sizes with Pillow."""
from io import BytesIO
from pathlib import Path
import struct
from PIL import Image, ImageDraw

ASSETS = Path(__file__).resolve().parents[1] / "src/NexShell.Desktop/Assets"
SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)


def frame(size):
    scale = 4 * size / 256
    image = Image.new("RGBA", (4 * size, 4 * size))
    mask = Image.new("L", image.size)
    bounds = tuple(round(v * scale) for v in (7, 7, 249, 249))
    ImageDraw.Draw(mask).rounded_rectangle(bounds, radius=round(63 * scale), fill=255)
    for y in range(image.height):
        for x in range(image.width):
            t = (x + y) / (image.width + image.height - 2)
            start, end = ((79, 96, 121), (41, 53, 72)) if t < .48 else ((41, 53, 72), (16, 24, 35))
            f = t / .48 if t < .48 else (t - .48) / .52
            image.putpixel((x, y), tuple(round(a + (b - a) * f) for a, b in zip(start, end)) + (mask.getpixel((x, y)),))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle(bounds, radius=round(63 * scale), outline=(133, 152, 178, 210), width=max(1, round(2 * scale)))

    def stroke(points, color, weight):
        coordinates = [(round(x * scale), round(y * scale)) for x, y in points]
        draw.line(coordinates, fill=color, width=round(weight * scale), joint="curve")
        radius = weight * scale / 2
        for x, y in coordinates:
            draw.ellipse((round(x-radius), round(y-radius), round(x+radius), round(y+radius)), fill=color)

    small = size <= 24
    stroke(((56, 49 if small else 52), (198, 49 if small else 52)), "#B7CDE9", 14 if small else 11)
    stroke(((64, 189), (64, 87), (188, 189), (188, 87)), "#ECF4FF", 23 if small else 19)
    return image.resize((size, size), Image.Resampling.LANCZOS)


def main():
    images = [frame(size) for size in SIZES]
    entries = []
    offset = 6 + 16 * len(images)
    with (ASSETS / "NexShell.ico").open("wb") as icon:
        icon.write(struct.pack("<HHH", 0, 1, len(images)))
        for image in images:
            png = BytesIO()
            image.save(png, "PNG", optimize=True)
            data = png.getvalue()
            size = image.width % 256
            icon.write(struct.pack("<BBBBHHII", size, size, 0, 0, 1, 32, len(data), offset))
            entries.append(data)
            offset += len(data)
        icon.writelines(entries)
    images[6].save(ASSETS / "NexShell.png", optimize=True)


if __name__ == "__main__":
    main()
