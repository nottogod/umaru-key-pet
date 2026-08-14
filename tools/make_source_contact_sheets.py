from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
SOURCE_DIR = ROOT / "tmp" / "himoutodomaumaru"
OUTPUT_DIR = ROOT / "tmp" / "contact-sheets"
CELL = 128
COLS = 6
ROWS = 5


def main() -> None:
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    files = sorted(SOURCE_DIR.glob("[0-9][0-9][0-9].png"))
    font = ImageFont.load_default(size=16)

    for sheet_index in range((len(files) + COLS * ROWS - 1) // (COLS * ROWS)):
        sheet = Image.new("RGB", (COLS * CELL, ROWS * CELL), "#20252a")
        draw = ImageDraw.Draw(sheet)
        batch = files[sheet_index * COLS * ROWS : (sheet_index + 1) * COLS * ROWS]
        for index, path in enumerate(batch):
            image = Image.open(path).convert("RGB")
            image.thumbnail((CELL, CELL), Image.Resampling.LANCZOS)
            x = (index % COLS) * CELL
            y = (index // COLS) * CELL
            sheet.paste(image, (x + (CELL - image.width) // 2, y + (CELL - image.height) // 2))
            draw.rectangle((x + 3, y + 3, x + 47, y + 25), fill="#11161acc")
            draw.text((x + 8, y + 5), path.stem, fill="white", font=font)
        sheet.save(OUTPUT_DIR / f"sheet-{sheet_index + 1}.jpg", quality=90)


if __name__ == "__main__":
    main()
