"""Makes the pictures of the front page (README.md) from the recordings in docs/images/tour.

    python src/tools/make_front_page_pictures.py

Writes demo.gif, sintran.gif, keyboard.gif, graphics.gif, mainframe.gif and main.png in docs/images/readme. The recordings themselves are made
by src/tools/make-showcase-gifs.ps1 and, for the machines, live over MCP; run this again after one
of them has changed. Needs: pip install pillow

A recording of the terminal area alone gets a title bar here, so that a reader sees a program window
and not a black rectangle. Nothing else is drawn: every screen is a frame of a real session.
"""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
TOUR = os.path.join(ROOT, "docs", "images", "tour")
OUT = os.path.join(ROOT, "docs", "images", "readme")
BAR, WIDTH = 34, 960
TOP, HEIGHT = 50, 500   # the recordings have 50 empty rows above and below the terminal

# recording, frame, what the title bar says
DEMO = [
    ("notis-bg-chart", -1, "TDV 2200"),
    ("sintran-ped", 4, "TDV 2200"),
    ("nd500-led-planc", 4, "TDV 2200"),
    ("tk5-tso-ispf", 2, "IBM 3279"),
    ("tk5-tso-ispf", -1, "IBM 3279"),
    ("unix-xterm", 2, "xterm"),
    ("unix-xterm", -1, "xterm"),
]
# The editor first: the first frame is what a reader sees before the recording plays.
SINTRAN = [("sintran-ped", i, "TDV 2200") for i in (4, 1, 2, 3, 4, 5, 6, 7, 9)]
# Without the logon screen, which has the e-mail addresses of the people who made TK5 on it.
MAINFRAME = [("tk5-tso-ispf", i, "IBM 3279") for i in range(2, 7)]
KEYBOARD = (0, 120, 960, 485)   # the keyboard window without the empty space round it
GRAPHICS = [(0, 1600), (3, 1600)] + [(i, 300) for i in range(19, 31)] + [(46, 2400)]


def frame(name, index):
    with Image.open(os.path.join(TOUR, name + ".gif")) as im:
        im.seek(index if index >= 0 else im.n_frames + index)
        picture = im.convert("RGB")
        picture.info.clear()   # the transparent colour of the recording means nothing here
        return picture


def window(picture, title):
    """The picture under a title bar, with the program's icon."""
    out = Image.new("RGB", (WIDTH, HEIGHT + BAR), "#2b2b2b")
    with Image.open(os.path.join(ROOT, "src", "assets", "RetroTerm-512.png")) as icon:
        small = icon.convert("RGBA").resize((22, 22), Image.LANCZOS)
    out.paste(small, (10, 6), small)
    draw = ImageDraw.Draw(out)
    draw.text((42, 8), "RetroTerm - " + title, font=ImageFont.load_default(15), fill="#e6e6e6")
    for i in range(3):  # minimise, maximise, close
        x = WIDTH - 110 + i * 38
        if i == 0:
            draw.line((x, 18, x + 11, 18), fill="#c8c8c8")
        elif i == 1:
            draw.rectangle((x, 12, x + 11, 23), outline="#c8c8c8")
        else:
            draw.line((x, 12, x + 11, 23), fill="#c8c8c8")
            draw.line((x + 11, 12, x, 23), fill="#c8c8c8")
    out.paste(picture.crop((0, TOP, WIDTH, TOP + HEIGHT)), (0, BAR))
    return out


def save_gif(path, frames, times):
    frames = [f.quantize(colors=128, dither=Image.Dither.NONE) for f in frames]
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=times, loop=0, optimize=True)
    print(path, os.path.getsize(path))


def main():
    os.makedirs(OUT, exist_ok=True)
    shots = [window(frame(n, i), t) for n, i, t in DEMO]
    save_gif(os.path.join(OUT, "demo.gif"), shots, [1500] * (len(shots) - 1) + [2400])
    save_gif(os.path.join(OUT, "graphics.gif"), [frame("dec-graphics", i) for i, _ in GRAPHICS], [t for _, t in GRAPHICS])

    for name, shown in (("sintran", SINTRAN), ("mainframe", MAINFRAME)):
        save_gif(os.path.join(OUT, name + ".gif"), [window(frame(n, i), t) for n, i, t in shown], [1600] * (len(shown) - 1) + [2400])
    with Image.open(os.path.join(TOUR, "virtual-keyboard.gif")) as im:
        count = im.n_frames
    save_gif(os.path.join(OUT, "keyboard.gif"), [frame("virtual-keyboard", i).crop(KEYBOARD) for i in range(count)], [1000] * (count - 1) + [2400])

    card = Image.new("RGB", (1200, 675), "#16191a")   # the card on the website, 16:9
    shot = shots[0]
    size = (1160, round(shot.height * 1160 / shot.width))
    card.paste(shot.resize(size, Image.LANCZOS), ((1200 - size[0]) // 2, (675 - size[1]) // 2))
    card.save(os.path.join(OUT, "main.png"), optimize=True)


if __name__ == "__main__":
    main()
