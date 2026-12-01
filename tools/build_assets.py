import argparse
import os
import struct
import math
import numpy as np
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
SCRATCH_IMAGES = os.environ.get("MACINTOSH_SOURCE_IMAGES", os.path.join(PROJECT_ROOT, "raw_images"))
OUT_DIR = os.path.join(PROJECT_ROOT, "assets")
os.makedirs(OUT_DIR, exist_ok=True)

SCENE_NAMES = [
    "IconGarden",
    "System6ControlPanel",
    "MacWrite1984",
    "MacPaint",
    "DeskAccessories",
    "FinderWindow",
    "FinderTrash",
    "AlertSounds",
    "MacWriteCrazyOnes",
    "MacPaintHello",
    "System1ControlPanel",
    "MacWriteEmpty",
    "QuitDialog",
    "StartupDesktop",
    "StartupWelcome",
]

# Native dimensions and frame counts for all 17 Apple sprite sheets:
# (filename, total_w, total_h, frame_count)
SPRITE_SPECS = [
    ("Bomb", "Bomb.png", 128, 32, 4),
    ("CancelButton", "CancelButton.png", 148, 18, 2),
    ("Clarus", "Clarus.png", 64, 32, 2),
    ("CloseBox", "CloseBox.png", 128, 32, 4),
    ("Disks", "Disks.png", 64, 32, 2),
    ("FolderIcon", "FolderIcon.png", 256, 48, 4),
    ("HappyMac", "HappyMac.png", 448, 32, 14),
    ("MacWriteStyleMenu", "MacWriteStyleMenu.png", 119, 213, 1),
    ("PuzzleTiles", "PuzzleTiles.png", 320, 20, 16),
    ("RadioButton", "RadioButton.png", 64, 16, 4),
    ("RadioSys1_0", "RadioButtonSystem1Number0.png", 64, 16, 4),
    ("RadioSys1_1", "RadioButtonSystem1Number1.png", 64, 16, 4),
    ("ResEdit", "ResEdit.png", 608, 32, 19),
    ("Slider", "Slider.png", 23, 11, 1),
    ("StartupIcons", "StartupIcons.png", 96, 32, 3),
    ("Trash", "Trash.png", 64, 32, 2),
    ("TrashIcon", "TrashIcon.png", 256, 48, 4),
]

def load_scene_1bit(name):
    p = os.path.join(SCRATCH_IMAGES, name + ".png")
    im = Image.open(p).convert("L")
    assert im.size == (5120, 3420), f"Unexpected size for {name}: {im.size}"
    arr = np.array(im)[5::10, 5::10]
    # 1 = black (active foreground pixel), 0 = white (background)
    bits = (arr < 128).astype(np.uint8)
    return np.packbits(bits.reshape(-1), bitorder="little").tobytes()

def load_sprite_frames(fn, nw, nh, nframes):
    p = os.path.join(SCRATCH_IMAGES, fn)
    im = Image.open(p).convert("RGBA")
    xs = ((np.arange(nw) + 0.5) * im.width / nw).astype(int)
    ys = ((np.arange(nh) + 0.5) * im.height / nh).astype(int)
    arr = np.array(im)[np.ix_(ys, xs)]
    fw = nw // nframes
    fh = nh
    frames = []
    for f in range(nframes):
        sub = arr[:, f * fw : (f + 1) * fw]
        # Each pixel: bit 0 = opaque (alpha > 128), bit 1 = black (lum < 128)
        opaque = (sub[:, :, 3] > 128).astype(np.uint8)
        black = ((sub[:, :, 0].astype(int) + sub[:, :, 1].astype(int) + sub[:, :, 2].astype(int)) < 384).astype(np.uint8)
        packed = (opaque | (black << 1)).astype(np.uint8).tobytes()
        frames.append(packed)
    return fw, fh, frames

def make_cursor_frames():
    """Authentic 16x16 Macintosh cursors: (name, hotspot_x, hotspot_y, list of 16x16 uint8 (bit0=opaque, bit1=black))"""
    cursors = []

    def parse_art(rows):
        out = bytearray(256)
        for y, row in enumerate(rows[:16]):
            for x, ch in enumerate(row[:16]):
                if ch == '#':   # black pixel
                    out[y * 16 + x] = 3
                elif ch == '.': # white border/interior pixel
                    out[y * 16 + x] = 1
                else:           # transparent
                    out[y * 16 + x] = 0
        return bytes(out)

    # 1. Classic Macintosh Arrow Cursor (CURS 0)
    arrow = parse_art([
        "#               ",
        "##              ",
        "#.#             ",
        "#..#            ",
        "#...#           ",
        "#....#          ",
        "#.....#         ",
        "#......#        ",
        "#.......#       ",
        "#........#      ",
        "#.....#####     ",
        "#..#..#         ",
        "#.# #..#        ",
        "##  #..#        ",
        "#    #..#       ",
        "     ####       ",
    ])
    cursors.append(("Arrow", 1, 1, [arrow]))

    # 2. Classic Macintosh Watch Cursor (8 frames with rotating minute/hour hands!)
    watch_base = [
        "    ######      ",
        "    ######      ",
        "   ########     ",
        "  ##......##    ",
        " ##........##   ",
        " ##........##   ",
        " ##........###  ",
        " ##........###  ",
        " ##........##   ",
        " ##........##   ",
        "  ##......##    ",
        "   ########     ",
        "    ######      ",
        "    ######      ",
        "                ",
        "                ",
    ]
    hand_dirs = [(0, -3), (2, -2), (3, 0), (2, 2), (0, 3), (-2, 2), (-3, 0), (-2, -2)]
    watch_frames = []
    for hx, hy in hand_dirs:
        grid = [list(r) for r in watch_base]
        cx, cy = 6, 7
        grid[cy][cx] = '#'
        # hour hand pointing right/up, minute hand rotating
        grid[cy][cx + 1] = '#'
        steps = max(abs(hx), abs(hy))
        for s in range(1, steps + 1):
            px = cx + round(hx * s / steps)
            py = cy + round(hy * s / steps)
            if 0 <= px < 16 and 0 <= py < 16:
                grid[py][px] = '#'
        watch_frames.append(parse_art(["".join(r) for r in grid]))
    cursors.append(("Watch", 6, 7, watch_frames))

    # 3. Classic Macintosh Spinning Beachball Cursor (4 frames)
    ball_frames = []
    for phase in range(4):
        grid = [[" "]*16 for _ in range(16)]
        cx, cy = 7.5, 7.5
        for y in range(16):
            for x in range(16):
                d = math.hypot(x - cx, y - cy)
                if d <= 6.3:
                    if d >= 5.2:
                        grid[y][x] = '#'
                    else:
                        ang = (math.atan2(y - cy, x - cx) + phase * math.pi / 4.0) % (2 * math.pi)
                        q = int(ang / (math.pi / 2.0)) % 2
                        grid[y][x] = '#' if q == 0 else '.'
        ball_frames.append(parse_art(["".join(r) for r in grid]))
    cursors.append(("Ball", 7, 7, ball_frames))

    # 4. Classic MacPaint / HyperCard Grabber Hand Cursor
    hand = parse_art([
        "     ##  ##     ",
        "    #..##..###  ",
        "    #..##..#..# ",
        "  ###..##..#..##",
        " #..#..##..#..#.",
        " #..#.........#.",
        "  #...........#.",
        "  #...........# ",
        "   #.........#  ",
        "   #.........#  ",
        "    #.......#   ",
        "    #########   ",
        "                ",
        "                ",
        "                ",
        "                ",
    ])
    cursors.append(("Hand", 7, 5, [hand]))

    # 5. Classic Crosshair Cursor
    cross = parse_art([
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "                ",
        "###### . ###### ",
        "                ",
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "       #        ",
        "                ",
    ])
    cursors.append(("Crosshair", 7, 7, [cross]))

    # 6. Classic I-Beam Text Cursor
    ibeam = parse_art([
        " ### ###        ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        "    #           ",
        " ### ###        ",
        "                ",
        "                ",
        "                ",
    ])
    cursors.append(("IBeam", 4, 6, [ibeam]))

    # 7. Classic MacPaint Pencil Cursor
    pencil = parse_art([
        "           ###  ",
        "          #..## ",
        "         #..#.# ",
        "        #..#.#  ",
        "       #..#.#   ",
        "      #..#.#    ",
        "     #..#.#     ",
        "    #..#.#      ",
        "   #..#.#       ",
        "  #..#.#        ",
        "  ####          ",
        " #..#           ",
        " #.#            ",
        " ##             ",
        " #              ",
        "                ",
    ])
    cursors.append(("Pencil", 1, 14, [pencil]))

    return cursors

def make_bitmap_fonts():
    """Pixel-authentic Geneva 12 & Chicago 12 bitmap glyphs for live Macintosh clock, date, and calculator."""
    # Geneva 12: crisp 1-px stroke classic Macintosh UI font (height 12, baseline y=9)
    geneva_defs = {
        ' ': (4, []),
        '0': (7, [" #### ", "#    #", "#   ##", "#  # #", "# #  #", "##   #", "#    #", " #### ", "      "]),
        '1': (5, ["  # ", " ## ", "  # ", "  # ", "  # ", "  # ", "  # ", " ###", "    "]),
        '2': (7, [" #### ", "#    #", "     #", "   ## ", "  #   ", " #    ", "#     ", "######", "      "]),
        '3': (7, [" #### ", "#    #", "     #", "  ### ", "     #", "     #", "#    #", " #### ", "      "]),
        '4': (7, ["   ## ", "  # # ", " #  # ", "#   # ", "######", "    # ", "    # ", "    # ", "      "]),
        '5': (7, ["######", "#     ", "#     ", "##### ", "     #", "     #", "#    #", " #### ", "      "]),
        '6': (7, [" #### ", "#    #", "#     ", "##### ", "#    #", "#    #", "#    #", " #### ", "      "]),
        '7': (7, ["######", "     #", "    # ", "   #  ", "  #   ", "  #   ", "  #   ", "  #   ", "      "]),
        '8': (7, [" #### ", "#    #", "#    #", " #### ", "#    #", "#    #", "#    #", " #### ", "      "]),
        '9': (7, [" #### ", "#    #", "#    #", "#    #", " #####", "     #", "#    #", " #### ", "      "]),
        ':': (3, ["  ", "  ", "# ", "  ", "  ", "  ", "# ", "  ", "  "]),
        '/': (6, ["    # ", "    # ", "   #  ", "   #  ", "  #   ", "  #   ", " #    ", " #    ", "      "]),
        '-': (5, ["    ", "    ", "    ", "    ", "####", "    ", "    ", "    ", "    "]),
        '.': (3, ["  ", "  ", "  ", "  ", "  ", "  ", "  ", "# ", "  "]),
        'A': (8, ["  ###  ", " #   # ", "#     #", "#     #", "#######", "#     #", "#     #", "#     #", "       "]),
        'P': (7, ["##### ", "#    #", "#    #", "##### ", "#     ", "#     ", "#     ", "#     ", "      "]),
        'M': (9, ["#      #", "##    ##", "# #  # #", "#  ##  #", "#      #", "#      #", "#      #", "#      #", "        "]),
    }

    # Chicago 12: iconic 2-px vertical stem Susan Kare Macintosh system font!
    chicago_defs = {
        ' ': (4, []),
        '0': (8, [" ##### ", "##   ##", "##   ##", "##   ##", "##   ##", "##   ##", "##   ##", " ##### ", "       "]),
        '1': (6, ["  ## ", " ### ", "  ## ", "  ## ", "  ## ", "  ## ", "  ## ", " ####", "     "]),
        '2': (8, [" ##### ", "##   ##", "     ##", "   ### ", "  ##   ", " ##    ", "##     ", "#######", "       "]),
        '3': (8, [" ##### ", "##   ##", "     ##", "  #### ", "     ##", "     ##", "##   ##", " ##### ", "       "]),
        '4': (8, ["   ### ", "  #### ", " ## ## ", "##  ## ", "#######", "    ## ", "    ## ", "    ## ", "       "]),
        '5': (8, ["#######", "##     ", "##     ", "###### ", "     ##", "     ##", "##   ##", " ##### ", "       "]),
        '6': (8, [" ##### ", "##   ##", "##     ", "###### ", "##   ##", "##   ##", "##   ##", " ##### ", "       "]),
        '7': (8, ["#######", "     ##", "    ## ", "   ##  ", "  ##   ", "  ##   ", "  ##   ", "  ##   ", "       "]),
        '8': (8, [" ##### ", "##   ##", "##   ##", " ##### ", "##   ##", "##   ##", "##   ##", " ##### ", "       "]),
        '9': (8, [" ##### ", "##   ##", "##   ##", " ######", "     ##", "     ##", "##   ##", " ##### ", "       "]),
        ':': (4, ["   ", "   ", "## ", "## ", "   ", "## ", "## ", "   ", "   "]),
        '/': (7, ["    ##", "    ##", "   ## ", "   ## ", "  ##  ", "  ##  ", " ##   ", " ##   ", "      "]),
        '-': (6, ["     ", "     ", "     ", "     ", "#####", "     ", "     ", "     ", "     "]),
        '.': (4, ["   ", "   ", "   ", "   ", "   ", "   ", "## ", "## ", "   "]),
        'A': (9, ["  ####  ", " ##  ## ", "##    ##", "##    ##", "########", "##    ##", "##    ##", "##    ##", "        "]),
        'P': (8, ["###### ", "##   ##", "##   ##", "###### ", "##     ", "##     ", "##     ", "##     ", "       "]),
        'M': (10, ["##     ##", "###   ###", "#### ####", "## ### ##", "##  #  ##", "##     ##", "##     ##", "##     ##", "         "]),
    }

    def pack_font(defs):
        glyphs = []
        for ch, (adv, rows) in sorted(defs.items(), key=lambda x: ord(x[0])):
            h = 12
            buf = bytearray(adv * h)
            top_pad = 2
            for ry, rstr in enumerate(rows):
                if top_pad + ry >= h:
                    break
                for rx, c in enumerate(rstr):
                    if rx < adv and c == '#':
                        buf[(top_pad + ry) * adv + rx] = 1
            glyphs.append((ord(ch), adv, h, bytes(buf)))
        return glyphs

    return [("Geneva12", pack_font(geneva_defs)), ("Chicago12", pack_font(chicago_defs))]

def make_hello_calligraphy_frames():
    """Generate 32 progressive frames of Steve Jobs's iconic 1984 Macintosh 'hello' brush calligraphy for MacPaintHello!"""
    # Coordinates inside MacPaintHello canvas: x in [62..496], y in [48..294]
    # Let's define smooth Catmull-Rom / Bezier brush strokes spelling cursive 'hello' centered around (275, 168)
    strokes = [
        # 'h' ascender loop + arch
        [(188, 178), (202, 152), (214, 120), (218, 96), (213, 88), (205, 98), (200, 128), (196, 166), (194, 194),
         (197, 176), (208, 158), (220, 152), (226, 160), (224, 182), (227, 192), (238, 188)],
        # 'e' loop
        [(238, 188), (250, 178), (260, 166), (262, 155), (253, 151), (244, 160), (242, 178), (249, 192), (263, 190), (275, 176)],
        # first 'l' tall loop
        [(275, 176), (289, 150), (301, 116), (304, 92), (298, 86), (290, 98), (285, 134), (284, 174), (290, 192), (304, 184)],
        # second 'l' tall loop
        [(304, 184), (318, 154), (330, 118), (333, 92), (327, 86), (319, 98), (314, 134), (313, 174), (320, 192), (335, 182)],
        # 'o' + flourish tail
        [(335, 182), (344, 164), (356, 154), (367, 160), (368, 178), (358, 192), (346, 188), (344, 172), (355, 162), (372, 164), (388, 158)]
    ]

    # Sample dense polyline
    pts = []
    for st in strokes:
        for i in range(len(st) - 1):
            x0, y0 = st[i]
            x1, y1 = st[i + 1]
            dist = max(2, int(math.hypot(x1 - x0, y1 - y0)))
            for k in range(dist):
                t = k / dist
                pts.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
    # Bounding box: x in [176..400] (w=224), y in [78..206] (h=128)
    bx, by, bw, bh = 176, 78, 224, 128
    nframes = 36
    frames = []
    for f in range(nframes):
        im = Image.new("L", (bw, bh), 0)
        draw = ImageDraw.Draw(im)
        upto = int((f + 1) * len(pts) / nframes)
        for px, py in pts[:upto]:
            lx, ly = px - bx, py - by
            # Classic MacPaint italic calligraphy brush (5x3 angled nib)
            draw.ellipse((lx - 2.5, ly - 2.0, lx + 2.5, ly + 2.0), fill=255)
        arr = (np.array(im) > 128).astype(np.uint8)
        # bit0 = opaque (only draw black brush pixels so canvas stays clean), bit1 = black
        packed = (arr * 3).astype(np.uint8).tobytes()
        frames.append(packed)
    return bx, by, bw, bh, frames

def build_pak():
    out_path = os.path.join(OUT_DIR, "macintosh.bin")
    with open(out_path, "wb") as fp:
        # Header: magic "MAC40\x00\x01\x00"
        fp.write(b"MAC40\x00\x01\x00")

        # 1. Scenes (15 scenes, 512x342 packed 1-bit = 21888 bytes each)
        fp.write(struct.pack("<I", len(SCENE_NAMES)))
        for sname in SCENE_NAMES:
            nb = sname.encode("utf-8")
            data = load_scene_1bit(sname)
            fp.write(struct.pack("<HII", len(nb), 512, 342))
            fp.write(nb)
            fp.write(struct.pack("<I", len(data)))
            fp.write(data)

        # 2. Sprites (17 Apple sprites + 1 HelloCalligraphy sprite = 18 sprites)
        hello_bx, hello_by, hello_bw, hello_bh, hello_frames = make_hello_calligraphy_frames()
        total_sprites = len(SPRITE_SPECS) + 1
        fp.write(struct.pack("<I", total_sprites))
        for sname, fn, nw, nh, nf in SPRITE_SPECS:
            fw, fh, frames = load_sprite_frames(fn, nw, nh, nf)
            nb = sname.encode("utf-8")
            fp.write(struct.pack("<HIII", len(nb), fw, fh, len(frames)))
            fp.write(nb)
            for fr in frames:
                fp.write(fr)

        # Write HelloCalligraphy sprite
        nb = b"HelloCalligraphy"
        fp.write(struct.pack("<HIII", len(nb), hello_bw, hello_bh, len(hello_frames)))
        fp.write(nb)
        for fr in hello_frames:
            fp.write(fr)

        # 3. Cursors
        cursors = make_cursor_frames()
        fp.write(struct.pack("<I", len(cursors)))
        for cname, hx, hy, cframes in cursors:
            nb = cname.encode("utf-8")
            fp.write(struct.pack("<HhhI", len(nb), hx, hy, len(cframes)))
            fp.write(nb)
            for cf in cframes:
                fp.write(cf)

        # 4. Fonts
        fonts = make_bitmap_fonts()
        fp.write(struct.pack("<I", len(fonts)))
        for fname, glyphs in fonts:
            nb = fname.encode("utf-8")
            fp.write(struct.pack("<HI", len(nb), len(glyphs)))
            fp.write(nb)
            for code, gw, gh, gbytes in glyphs:
                fp.write(struct.pack("<HBB", code, gw, gh))
                fp.write(gbytes)

    size_kb = os.path.getsize(out_path) / 1024.0
    print(f"Built {out_path} successfully ({size_kb:.1f} KB)")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Pack 1-bit Macintosh scenes, sprites, cursors, and fonts into assets/macintosh.bin")
    parser.add_argument("--images-dir", default=SCRATCH_IMAGES, help="Directory containing source PNG assets")
    parser.add_argument("--out-dir", default=OUT_DIR, help="Output assets directory")
    args = parser.parse_args()
    SCRATCH_IMAGES = args.images_dir
    OUT_DIR = args.out_dir
    os.makedirs(OUT_DIR, exist_ok=True)
    build_pak()
