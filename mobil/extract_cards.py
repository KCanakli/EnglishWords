import os
import shutil
import pymupdf as fitz
from PIL import Image, ImageDraw

PROJECT_DIR = os.path.dirname(os.path.abspath(__file__))
UPLOADED_PDF = r"C:\Users\kamuran\.gemini\antigravity\brain\896f6f7f-1bac-408f-9f45-f3c9372172f6\.user_uploaded\media_1795722938199_5b004869.pdf"
LOCAL_PDF = os.path.join(PROJECT_DIR, "ing sebo.pdf")
OUTPUT_DIR = os.path.join(PROJECT_DIR, "Resources", "Images", "cards")
WWW_CARDS_DIR = os.path.join(os.path.dirname(PROJECT_DIR), "www", "cards")

# Mapping from Card Id (1..40 in cards.json) to (row, col) in the 8x5 PDF grid (0-indexed)
CARD_GRID_POS = {
    1:  (0, 0),  # revise lessons
    2:  (0, 1),  # revise new words
    3:  (1, 0),  # practise with games
    4:  (0, 2),  # review notes
    5:  (0, 3),  # review homework
    6:  (1, 1),  # repeat words
    7:  (1, 2),  # write down new words
    8:  (1, 3),  # take notes
    9:  (2, 0),  # focus on a project
    10: (2, 1),  # search online
    11: (2, 2),  # do research
    12: (2, 3),  # recycle paper
    13: (3, 0),  # prepare a presentation
    14: (3, 1),  # write a brief
    15: (3, 2),  # count materials
    16: (3, 3),  # share ideas
    17: (4, 0),  # work on a task
    18: (4, 1),  # continue working
    19: (4, 2),  # use a learning method
    20: (4, 3),  # study alone
    21: (0, 4),  # practise English
    22: (1, 4),  # mark important points
    23: (2, 4),  # remember
    24: (3, 4),  # share tasks
    25: (4, 4),  # study together
    26: (5, 0),  # study hard
    27: (5, 1),  # work alone
    28: (5, 2),  # work in pairs
    29: (5, 3),  # work in groups
    30: (5, 4),  # read silently
    31: (6, 0),  # read aloud
    32: (6, 1),  # read in turns
    33: (6, 2),  # read one by one
    34: (6, 3),  # read one after another
    35: (6, 4),  # ask each other questions
    36: (7, 0),  # discuss the answers
    37: (7, 1),  # role play
    38: (7, 3),  # have a drama course
    39: (7, 4),  # learn easily
    40: (7, 2),  # act out a dialogue
}

CARD_TITLES = {
    1: "revise lessons", 2: "revise new words", 3: "practise with games", 4: "review notes",
    5: "review homework", 6: "repeat words", 7: "write down new words", 8: "take notes",
    9: "focus on a project", 10: "search online", 11: "do research", 12: "recycle paper",
    13: "prepare a presentation", 14: "write a brief", 15: "count materials", 16: "share ideas",
    17: "work on a task", 18: "continue working", 19: "use a learning method", 20: "study alone",
    21: "practise English", 22: "mark important points", 23: "remember", 24: "share tasks",
    25: "study together", 26: "study hard", 27: "work alone", 28: "work in pairs",
    29: "work in groups", 30: "read silently", 31: "read aloud", 32: "read in turns",
    33: "read one by one", 34: "read one after another", 35: "ask each other questions", 36: "discuss the answers",
    37: "role play", 38: "have a drama course", 39: "learn easily", 40: "act out a dialogue"
}


def find_grid_boxes(pil_img):
    """
    Detects the 8 row (y0, y1) bounds and for each row detects the exact 5 box (x0, y0, x1, y1) bounds.
    """
    w, h = pil_img.size
    gray = pil_img.convert("L")
    pix = gray.load()

    margin_x = int(w * 0.06)
    margin_y_top = int(h * 0.06)
    margin_y_bot = int(h * 0.94)

    def count_horiz_border_runs(y):
        runs = 0
        run_len = 0
        min_run = int(w * 0.07)
        for x in range(margin_x, w - margin_x):
            if pix[x, y] < 75:
                run_len += 1
            else:
                if run_len >= min_run:
                    runs += 1
                run_len = 0
        if run_len >= min_run:
            runs += 1
        return runs

    horiz_border_ys = [y for y in range(margin_y_top, margin_y_bot) if count_horiz_border_runs(y) >= 3]
    y_lines = []
    for y in horiz_border_ys:
        if not y_lines or y - y_lines[-1][-1] > int(h * 0.008):
            y_lines.append([y])
        else:
            y_lines[-1].append(y)
    y_centers = [int(sum(cluster) / len(cluster)) for cluster in y_lines]

    min_box_h = int(h * 0.055)
    max_box_h = int(h * 0.095)
    row_bounds = []
    i = 0
    while i < len(y_centers):
        for j in range(i + 1, len(y_centers)):
            dh = y_centers[j] - y_centers[i]
            if min_box_h <= dh <= max_box_h:
                row_bounds.append((y_centers[i], y_centers[j]))
                i = j
                break
        i += 1

    if len(row_bounds) != 8:
        raise RuntimeError(f"Expected 8 rows, got {len(row_bounds)}: {row_bounds}")

    grid_boxes = {}
    for r_idx, (ry0, ry1) in enumerate(row_bounds):
        xs = [
            x for x in range(140, w - 140)
            if any(pix[x, y] < 90 for y in range(ry0 - 6, ry0 + 10))
            or any(pix[x, y] < 90 for y in range(ry1 - 10, ry1 + 6))
        ]
        iv = []
        for x in xs:
            if not iv or x - iv[-1][1] > 35:
                iv.append([x, x])
            else:
                iv[-1][1] = x

        box_xs = []
        for ix0, ix1 in iv:
            if ix1 - ix0 < 150:
                continue
            lx = min(
                [x for x in range(max(100, ix0 - 45), ix0 + 25) if any(pix[x, y] < 90 for y in range(ry0 + 30, ry1 - 30))],
                default=ix0
            )
            rx = max(
                [x for x in range(ix1 - 25, min(w - 100, ix1 + 45)) if any(pix[x, y] < 90 for y in range(ry0 + 30, ry1 - 30))],
                default=ix1
            )
            box_xs.append((lx, rx))

        if len(box_xs) != 5:
            raise RuntimeError(f"Row {r_idx} expected 5 boxes, got {len(box_xs)}: {box_xs}")

        for c_idx, (ix0, ix1) in enumerate(box_xs):
            mid_x0 = ix0 + int((ix1 - ix0) * 0.25)
            mid_x1 = ix1 - int((ix1 - ix0) * 0.25)
            by0 = ry0
            for y in range(max(0, ry0 - 15), ry0 + 25):
                dark_cnt = sum(1 for x in range(mid_x0, mid_x1, 2) if pix[x, y] < 90)
                if dark_cnt > (mid_x1 - mid_x0) * 0.25:
                    by0 = y
                    break
            by1 = ry1
            for y in range(min(h - 1, ry1 + 15), ry1 - 25, -1):
                dark_cnt = sum(1 for x in range(mid_x0, mid_x1, 2) if pix[x, y] < 90)
                if dark_cnt > (mid_x1 - mid_x0) * 0.25:
                    by1 = y
                    break
            grid_boxes[(r_idx, c_idx)] = (ix0, by0, ix1, by1)

    return grid_boxes


def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    if not os.path.exists(LOCAL_PDF) and os.path.exists(UPLOADED_PDF):
        try:
            shutil.copy2(UPLOADED_PDF, LOCAL_PDF)
        except Exception:
            pass

    pdf_path = LOCAL_PDF if os.path.exists(LOCAL_PDF) else UPLOADED_PDF
    doc = fitz.open(pdf_path)
    page = doc[0]

    zoom = 4.0
    pix = page.get_pixmap(matrix=fitz.Matrix(zoom, zoom), alpha=False)
    img = Image.frombytes("RGB", [pix.width, pix.height], pix.samples)
    print(f"Rendered PDF page size: {img.width}x{img.height}")

    grid_boxes = find_grid_boxes(img)
    print(f"Detected all {len(grid_boxes)} individual card boxes!")

    pad = 4
    thumbs = []
    for card_id in range(1, 41):
        r, c = CARD_GRID_POS[card_id]
        x0, y0, x1, y1 = grid_boxes[(r, c)]
        crop_box = (max(0, x0 - pad), max(0, y0 - pad), min(img.width, x1 + pad), min(img.height, y1 + pad))
        card_img = img.crop(crop_box)
        out_path = os.path.join(OUTPUT_DIR, f"card_{card_id:02d}.png")
        card_img.save(out_path, "PNG", optimize=True)
        if os.path.isdir(WWW_CARDS_DIR):
            card_img.save(os.path.join(WWW_CARDS_DIR, f"card_{card_id:02d}.png"), "PNG", optimize=True)
        thumbs.append((card_id, CARD_TITLES[card_id], card_img))

    print(f"Successfully saved 40 card images to {OUTPUT_DIR}")

    cell_w, cell_h = 240, 220
    sheet = Image.new("RGB", (cell_w * 5, cell_h * 8), (255, 255, 255))
    draw = ImageDraw.Draw(sheet)
    for idx, (cid, title, cimg) in enumerate(thumbs):
        sr = idx // 5
        sc = idx % 5
        ox = sc * cell_w + 10
        oy = sr * cell_h + 6
        thumb = cimg.copy()
        thumb.thumbnail((210, 175))
        sheet.paste(thumb, (ox, oy))
        draw.text((ox, oy + 182), f"#{cid:02d}: {title}", fill=(0, 0, 0))

    verify_path = os.path.join(PROJECT_DIR, "verification_sheet.png")
    sheet.save(verify_path, "PNG")
    print(f"Saved verification sheet to {verify_path}")


if __name__ == "__main__":
    main()
