from collections import deque
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


ROOT = Path(__file__).resolve().parents[1]
SOURCE_DIR = ROOT / "tmp" / "himoutodomaumaru"
OUTPUT_DIR = ROOT / "Assets" / "UmaruCharacter"
OUTPUT_SIZE = (420, 360)
MASK_SCALE = 4


# Each mood uses a close head-and-shoulders frame. The polygon follows the
# outside of Umaru's hood so the original rectangular scene is not visible.
MOODS = (
    (
        111,
        [
            (76, 325), (77, 167), (91, 120), (108, 92), (110, 72),
            (128, 50), (149, 51), (165, 65), (218, 40), (326, 42),
            (361, 64), (380, 52), (401, 58), (411, 77), (408, 94),
            (428, 122), (435, 166), (435, 325),
        ],
    ),
    (
        58,
        [
            (36, 150), (43, 112), (56, 86), (54, 63), (65, 49),
            (82, 42), (101, 56), (148, 28), (351, 23), (413, 53),
            (448, 43), (477, 53), (486, 77), (483, 96), (507, 132),
            (512, 512), (0, 512),
        ],
    ),
    (
        111,
        [
            (76, 325), (77, 167), (91, 120), (108, 92), (110, 72),
            (128, 50), (149, 51), (165, 65), (218, 40), (326, 42),
            (361, 64), (380, 52), (401, 58), (411, 77), (408, 94),
            (428, 122), (435, 166), (435, 325),
        ],
    ),
    (
        90,
        [
            (8, 140), (15, 91), (12, 70), (26, 51), (48, 45),
            (73, 65), (126, 31), (376, 26), (425, 65), (451, 64),
            (476, 77), (486, 98), (485, 112), (499, 145),
            (506, 512), (18, 512),
        ],
    ),
)


def antialiased_polygon(size: tuple[int, int], points: list[tuple[int, int]]) -> Image.Image:
    large_size = (size[0] * MASK_SCALE, size[1] * MASK_SCALE)
    scaled_points = [(x * MASK_SCALE, y * MASK_SCALE) for x, y in points]
    mask = Image.new("L", large_size, 0)
    ImageDraw.Draw(mask).polygon(scaled_points, fill=255)
    return mask.resize(size, Image.Resampling.LANCZOS)


def fit_bottom_center(image: Image.Image, size: tuple[int, int]) -> Image.Image:
    image.thumbnail(size, Image.Resampling.LANCZOS)
    output = Image.new("RGBA", size, (0, 0, 0, 0))
    left = (size[0] - image.width) // 2
    top = size[1] - image.height
    output.alpha_composite(image, (left, top))
    return output


def extract_mood(source_number: int, points: list[tuple[int, int]]) -> Image.Image:
    source = Image.open(SOURCE_DIR / f"{source_number:03}.png").convert("RGBA")
    mask = antialiased_polygon(source.size, points)
    source.putalpha(Image.composite(source.getchannel("A"), Image.new("L", source.size, 0), mask))

    bounds = mask.getbbox()
    if bounds is None:
        raise RuntimeError(f"Mood {source_number:03} mask is empty")

    return fit_bottom_center(source.crop(bounds), OUTPUT_SIZE)


def extract_left_hand() -> Image.Image:
    source = Image.open(SOURCE_DIR / "043.png").convert("RGBA")
    crop_box = (96, 236, 176, 314)
    crop = source.crop(crop_box)

    # The palm and sleeve are the only light-colored connected shape in this
    # crop. Growing the matte by a few pixels keeps the original ink outline.
    pixels = crop.load()
    mask = Image.new("L", crop.size, 0)
    matte = mask.load()
    for y in range(crop.height):
        for x in range(crop.width):
            red, green, blue, alpha = pixels[x, y]
            if alpha > 0 and red > 190 and green > 180 and blue > 170:
                matte[x, y] = 255

    visited: set[tuple[int, int]] = set()
    components: list[list[tuple[int, int]]] = []
    for y in range(crop.height):
        for x in range(crop.width):
            if matte[x, y] == 0 or (x, y) in visited:
                continue
            component: list[tuple[int, int]] = []
            queue = deque([(x, y)])
            visited.add((x, y))
            while queue:
                current_x, current_y = queue.popleft()
                component.append((current_x, current_y))
                for offset_x, offset_y in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    neighbor = (current_x + offset_x, current_y + offset_y)
                    if (
                        0 <= neighbor[0] < crop.width
                        and 0 <= neighbor[1] < crop.height
                        and neighbor not in visited
                        and matte[neighbor[0], neighbor[1]] > 0
                    ):
                        visited.add(neighbor)
                        queue.append(neighbor)
            if len(component) >= 8:
                components.append(component)

    if not components:
        raise RuntimeError("No hand-colored component was found")

    hand_component = min(components, key=lambda points: sum(x for x, _ in points) / len(points))
    mask = Image.new("L", crop.size, 0)
    matte = mask.load()
    for x, y in hand_component:
        matte[x, y] = 255

    mask = mask.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(0.45))
    crop.putalpha(Image.composite(crop.getchannel("A"), Image.new("L", crop.size, 0), mask))
    bounds = mask.getbbox()
    if bounds is None:
        raise RuntimeError("Hand mask is empty")
    return crop.crop(bounds)


def main() -> None:
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

    for mood, (source_number, points) in enumerate(MOODS, start=1):
        extract_mood(source_number, points).save(OUTPUT_DIR / f"mood-{mood}.png")

    left_hand = extract_left_hand()
    left_hand.save(OUTPUT_DIR / "hand-left.png")
    left_hand.transpose(Image.Transpose.FLIP_LEFT_RIGHT).save(OUTPUT_DIR / "hand-right.png")


if __name__ == "__main__":
    main()
