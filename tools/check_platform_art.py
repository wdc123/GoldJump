"""
台子贴图出图规范检查工具（对应《台子出图规范.md》）

检查 Assets/Resources/UI 下被 PlatformConfig / goldPlatformPath 引用的台子贴图是否符合规范：
  1. 画布尺寸 1152 x 2048，PNG 透明背景
  2. 顶面中心在 (576, 900)
  3. 顶面水平宽度 691 像素（画布宽度 60%）
  4. 顶面高宽比与游戏相机投影一致（由 ConstConfig 的相机偏移和 PlatformConfig 的 Typ / Angle 计算）
  5. 台身不能伸进底部 92 像素（4.5%）裁切区（加载时会被裁掉；水印可以放在这里）

用法（项目根目录）：
  python tool.py art                      检查所有被配置引用的台子贴图（含金色台子）
  python tool.py art pf_2_6 ...           只检查指定资源（从 Assets/Resources/UI 读取，形状从配置查）
  python tool.py art D:/AI/新台子.png --typ 2 [--angle 45]
                                                    检查任意位置的图片（白底或透明底、任意尺寸都可以）
只读工具：只输出每张图的偏差值，不修改、不移动任何图片。
每张图会在 ArtCheck/ 下输出一张对照图：红线 = 规范要求的顶面轮廓，绿框 = 实际识别到的顶面范围。
有不合格的图时退出码为 1。

依赖：Pillow（pip install pillow）
"""
import argparse
import json
import math
import os
import re
import sys
from collections import deque

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # tools/ 的上一级 = Unity 项目根目录
UI_DIR = os.path.join(ROOT, "Assets", "Resources", "UI")
CONFIG_DIR = os.path.join(ROOT, "Assets", "Resources", "Config")
SPRITE_FACTORY = os.path.join(ROOT, "Assets", "Game", "Tool", "SpriteFactory.cs")
OUT_DIR = os.path.join(ROOT, "ArtCheck")

# ---- 规范值（必须与 SpriteFactory.cs 中 Art* 常量一致）----
CANVAS_W, CANVAS_H = 1152, 2048
ANCHOR_X, ANCHOR_Y = 576, 900
TOP_WIDTH = round(CANVAS_W * 0.6)          # 691
BOTTOM_CUT = int(CANVAS_H * 0.045)         # 92

# ---- 容差（AI 出图允许的误差）----
# 换算关系：游戏里台面屏幕宽 120 设计像素 = 规范图 691 像素。以下容差在游戏里造成的边缘偏差都不超过约 5 设计像素，
# 小于棋子底座半径，玩家看不出来。
TOL_CENTER = 15          # 顶面中心偏差（图片像素）→ 游戏内约 2.6 设计像素
TOL_WIDTH_RATIO = 0.03   # 顶面宽度相对误差 → 游戏内每侧边缘约 1.8 设计像素
TOL_ASPECT_RATIO = 0.15  # 顶面高宽比相对误差（AI 视角误差）→ 游戏内前后边缘各约 4～5 设计像素
MAX_SHAPE_ERROR = 0.10   # 形状 / 朝向误差：在顶面 21 个位置比较上下边缘与规范轮廓（按顶面高度归一）的偏差中位数。
                         # 实测：形状朝向正确 0.00～0.08；朝向画反或形状不对 0.13～0.36
NOTE_RATIO = 0.5         # 偏差超过容差的一半时，标记“接近上限”
EDGE_CONTRAST = 26       # 顶面识别：顶面前沿与侧面的颜色差阈值（模糊后上下 3 像素对比）
ALPHA_SOLID = 200        # 视为不透明的 alpha
ALPHA_EMPTY = 10         # 视为透明的 alpha

SHAPE_NAME = {1: "圆形", 2: "正方形", 3: "等边三角形"}


def rel(path):
    """项目内路径显示为相对路径，其他路径（如另一个盘）原样显示。"""
    try:
        return os.path.relpath(path, ROOT)
    except ValueError:
        return path


def load_json(name):
    with open(os.path.join(CONFIG_DIR, name), encoding="utf-8") as f:
        return json.load(f)


def camera_basis(cfg):
    """按 ConstConfig 相机偏移算出屏幕右 / 上方向（世界坐标）。"""
    ox, oy, oz = cfg.get("cameraOffsetX", 9), cfg.get("cameraOffsetY", 8), cfg.get("cameraOffsetZ", -9)
    n = math.sqrt(ox * ox + oy * oy + oz * oz)
    f = (-ox / n, -oy / n, -oz / n)                          # 相机朝向
    r = (f[2], 0.0, -f[0])                                   # cross(up, f)
    rn = math.sqrt(r[0] ** 2 + r[2] ** 2)
    r = (r[0] / rn, 0.0, r[2] / rn)
    u = (f[1] * r[2] - f[2] * r[1], f[2] * r[0] - f[0] * r[2], f[0] * r[1] - f[1] * r[0])  # cross(f, r)
    return r, u


def project(lx, ly, basis):
    """逻辑平面坐标 -> 屏幕坐标（与 IsoWorld.ToWorld 一致：world = (-ly, 0, lx)）。"""
    r, u = basis
    wx, wz = -ly, lx
    return wx * r[0] + wz * r[2], wx * u[0] + wz * u[2]


def shape_outline(typ, angle, basis):
    """返回规范顶面轮廓（屏幕坐标，外接尺寸任意）以及高宽比。与 PlatformShape.GetVertices 一致。"""
    if typ == 2 or typ == 3:
        n = 4 if typ == 2 else 3
        step = 360.0 / n
        first = angle - 90.0 - step / 2.0 - 45.0
        pts = [project(math.cos(math.radians(first + step * i)), math.sin(math.radians(first + step * i)), basis)
               for i in range(n)]
    else:
        pts = [project(math.cos(a), math.sin(a), basis) for a in [i * math.pi / 48 for i in range(96)]]
    xs = [p[0] for p in pts]
    ys = [p[1] for p in pts]
    w, h = max(xs) - min(xs), max(ys) - min(ys)
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    # 轮廓相对“几何中心”的偏移：圆 / 正方形外框中心即中心；三角形中心为重心（原点）
    return pts, h / w, (cx, cy), w


def legacy_names():
    try:
        with open(SPRITE_FACTORY, encoding="utf-8") as f:
            return set(re.findall(r'AddLegacy\(map, "(\w+)"', f.read()))
    except OSError:
        return set()


SAMPLE_FRACS = tuple(i / 10.0 * 0.8 for i in range(-10, 11))   # 21 个采样列（相对顶面中心，按半宽归一，覆盖 ±80%）


def spec_shape(typ, angle, basis):
    """规范顶面轮廓（屏幕坐标，y 向下）：返回 多边形点、高宽比、形状中心在外框中的比例位置、各采样列的上下边缘（按外框高度归一）。"""
    pts, aspect, _, _ = shape_outline(typ, angle, basis)
    poly = [(x, -y) for x, y in pts]
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    w, h = x1 - x0, y1 - y0

    def edges(xq):
        hits = []
        for i in range(len(poly)):
            (ax, ay), (bx, by) = poly[i], poly[(i + 1) % len(poly)]
            if ax != bx and (ax - xq) * (bx - xq) <= 0:
                hits.append(ay + (xq - ax) / (bx - ax) * (by - ay))
        return (min(hits) - y0) / h, (max(hits) - y0) / h

    profile = [edges(x0 + w / 2 + f * w / 2) for f in SAMPLE_FRACS]
    return poly, aspect, ((0 - x0) / w, (0 - y0) / h), profile


def spec_polygon_on_canvas(typ, angle, basis):
    """规范顶面在规范画布上的轮廓（用于对照图）。"""
    poly, _, (ox, oy), _ = spec_shape(typ, angle, basis)
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    k = TOP_WIDTH / (max(xs) - min(xs))
    cx0 = min(xs) + ox * (max(xs) - min(xs))
    cy0 = min(ys) + oy * (max(ys) - min(ys))
    return [(ANCHOR_X + (x - cx0) * k, ANCHOR_Y + (y - cy0) * k) for x, y in poly]


# ============================================================ 背景处理（只在内存里，不修改原图）

WHITE_LEVEL = 238
WHITE_CHROMA = 18


def remove_white_background(im):
    """白底图：从四周边缘把连通的近白色像素设为透明。返回是否做了处理。"""
    w, h = im.size
    px = im.load()
    border = [(x, 0) for x in range(w)] + [(x, h - 1) for x in range(w)] + \
             [(0, y) for y in range(h)] + [(w - 1, y) for y in range(h)]
    if sum(1 for p in border[::7] if px[p][3] < 250) > len(border[::7]) * 0.5:
        return False

    def is_bg(c):
        return min(c[:3]) >= WHITE_LEVEL and max(c[:3]) - min(c[:3]) <= WHITE_CHROMA

    seen = set(p for p in border if is_bg(px[p]))
    q = deque(seen)
    while q:
        x, y = q.popleft()
        px[x, y] = (255, 255, 255, 0)
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and (nx, ny) not in seen and is_bg(px[nx, ny]):
                seen.add((nx, ny))
                q.append((nx, ny))
    return True


def keep_largest_object(im):
    """只保留面积最大的不透明连通块（台子本体），忽略水印、杂点。没有物体返回 False。"""
    w, h = im.size
    sw, sh = max(1, w // 2), max(1, h // 2)
    sp = im.resize((sw, sh)).load()
    label = [[0] * sw for _ in range(sh)]
    best_id, best_n, cur = 0, 0, 0
    for y in range(sh):
        for x in range(sw):
            if label[y][x] or sp[x, y][3] <= ALPHA_EMPTY:
                continue
            cur += 1
            label[y][x] = cur
            q = deque([(x, y)])
            n = 0
            while q:
                cx, cy = q.popleft()
                n += 1
                for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                    if 0 <= nx < sw and 0 <= ny < sh and not label[ny][nx] and sp[nx, ny][3] > ALPHA_EMPTY:
                        label[ny][nx] = cur
                        q.append((nx, ny))
            if n > best_n:
                best_id, best_n = cur, n
    if best_id == 0:
        return False
    px = im.load()
    for y in range(h):
        row = label[min(sh - 1, y // 2)]
        for x in range(w):
            if px[x, y][3] and row[min(sw - 1, x // 2)] != best_id:
                px[x, y] = (0, 0, 0, 0)
    return True


# ============================================================ 顶面测量

def measure_top_face(im, spec_profile):
    """
    测量顶面：顶面是物体最上方的平面。
      - 上边缘 = 每一列第一个不透明像素（物体轮廓），不受顶面颜色、花纹影响；
      - 下边缘 = 从上边缘往下，第一处颜色持续明显变化的位置（顶面前沿与侧面的交界）；
      - 顶面高度 = 用 21 列的下边缘按规范轮廓反推后取中位数，个别列被花纹、高光干扰不影响结果；
      - 宽度   = 顶面高度范围内物体轮廓的最大宽度。
    识别失败返回 None。
    """
    alpha = im.getchannel("A")
    ap = alpha.load()
    bbox = alpha.point(lambda v: 255 if v > ALPHA_SOLID else 0).getbbox()
    if not bbox:
        return None
    bx0, top, bx1, by1 = bbox
    blur = im.convert("RGB").filter(ImageFilter.BoxBlur(2)).load()

    def row_extent(y):
        xs = [x for x in range(bx0, bx1, 2) if ap[x, y] > ALPHA_SOLID]
        return (xs[0], xs[-1]) if xs else None

    def col_top(x):
        for y in range(top, by1):
            if ap[x, y] > ALPHA_SOLID:
                return y
        return None

    def col_bottom(x, start):
        for y in range(max(start, 3), by1 - 6):
            if ap[x, y] <= ALPHA_SOLID:
                return y
            a, b, c = blur[x, y - 3], blur[x, y + 3], blur[x, y + 6]
            if max(abs(a[i] - b[i]) for i in range(3)) > EDGE_CONTRAST and \
                    max(abs(a[i] - c[i]) for i in range(3)) > EDGE_CONTRAST:
                return y
        return None

    def widest(y_end):
        best = (0, None, None)
        for y in range(top, min(by1, int(y_end)) + 1):
            e = row_extent(y)
            if e and e[1] - e[0] > best[0]:
                best = (e[1] - e[0], e[0], e[1])
        return best

    rough = 0
    for y in range(top, min(by1, top + int(im.size[0] * 0.35))):
        e = row_extent(y)
        if e:
            rough = max(rough, e[1] - e[0])
    if rough <= 0:
        return None
    margin = max(12, int(rough * 0.035))      # 跳过顶面上沿的倒角高光

    height = rough * 0.6                       # 初值，迭代两次收敛
    width = left = right = None
    columns = []
    for _ in range(2):
        width, left, right = widest(top + height)
        if not width:
            return None
        cx = (left + right) / 2
        columns = []
        estimates = []
        for f, (et, eb) in zip(SAMPLE_FRACS, spec_profile):
            x = int(cx + f * width / 2)
            if not (0 <= x < im.size[0]):
                columns.append((None, None))
                continue
            t = col_top(x)
            b = col_bottom(x, t + margin) if t is not None else None
            columns.append((t, b))
            if b is not None and eb >= 0.3:
                estimates.append((b - top) / eb)
        if not estimates:
            return None
        estimates.sort()
        height = estimates[len(estimates) // 2]

    profile = [((t - top) / height if t is not None else None, (b - top) / height if b is not None else None)
               for t, b in columns]
    return {"left": left, "right": right, "top": top, "bottom": top + height, "width": width, "height": height,
            "profile": profile, "object_bottom": by1}


# ============================================================ 检查

def analyze(path, label, typ, angle, basis):
    """测量一张台子图相对规范的偏差（只读）。返回 (明细行, 错误, 提示)。实测中心 / 宽度放在 analyze.last_measure。"""
    analyze.last_measure = None
    lines, errors, notes = [], [], []
    if not os.path.exists(path):
        return lines, ["找不到文件 %s" % rel(path)], notes

    im = Image.open(path).convert("RGBA")
    W, H = im.size
    k = CANVAS_H / H                     # 换算到规范画布坐标
    size_line = "画布        %d x %d（规范 %d x %d）" % (W, H, CANVAS_W, CANVAS_H)
    if (W, H) != (CANVAS_W, CANVAS_H):
        if abs(W * CANVAS_H - H * CANVAS_W) <= max(W, H):
            size_line += "，比例正确，按 ×%.3f 换算后比较" % k
            notes.append("画布尺寸不是 %dx%d，导出时等比缩放到规范尺寸即可" % (CANVAS_W, CANVAS_H))
        else:
            size_line += "，比例不是 9:16，以下数值按高度换算"
            errors.append("画布比例不是 9:16")
    lines.append(size_line)

    work = im.copy()
    if remove_white_background(work):
        notes.append("原图是白底，已在内存中去底后测量；放进游戏前要导出透明背景")
    if not keep_largest_object(work):
        return lines, errors + ["图里没有找到物体"], notes
    _, aspect, (ox, oy), spec_profile = spec_shape(typ, angle, basis)
    face = measure_top_face(work, spec_profile)
    if face is None:
        return lines, errors + ["没有识别到顶面（顶面和侧面颜色太接近？）"], notes

    width = face["width"] * k
    height = face["height"] * k
    cx = (face["left"] + ox * face["width"]) * k
    cy = (face["top"] + oy * face["height"]) * k
    dx, dy = cx - ANCHOR_X, cy - ANCHOR_Y
    dw = width / TOP_WIDTH - 1
    da = (height / width) / aspect - 1
    diffs = []
    for (mt, mb), (et, eb) in zip(face["profile"], spec_profile):
        if mt is not None:
            diffs.append(abs(mt - et))
        if mb is not None:
            diffs.append(abs(mb - eb))
    # 取中位数：个别列被花纹、高光、阴影干扰时不影响判断；朝向或形状不对时大部分列都会偏
    diffs.sort()
    shape_err = diffs[len(diffs) // 2] if diffs else 1.0
    bottom = face["object_bottom"] * k

    def judge(value, limit):
        if abs(value) > limit:
            return "不合格"
        return "接近上限" if abs(value) > limit * NOTE_RATIO else "合格"

    r_center = judge(max(abs(dx), abs(dy)), TOL_CENTER)
    r_width = judge(dw, TOL_WIDTH_RATIO)
    r_aspect = judge(da, TOL_ASPECT_RATIO)
    r_shape = judge(shape_err, MAX_SHAPE_ERROR)
    r_bottom = "合格" if bottom <= CANVAS_H - BOTTOM_CUT else "不合格"

    lines.append("顶面中心    (%.0f, %.0f)，规范 (%d, %d)，偏差 dx=%+.0f dy=%+.0f 像素（允许 ±%d）  %s"
                 % (cx, cy, ANCHOR_X, ANCHOR_Y, dx, dy, TOL_CENTER, r_center))
    lines.append("顶面宽度    %.0f，规范 %d，偏差 %+.1f%%（允许 ±%.0f%%）  %s"
                 % (width, TOP_WIDTH, dw * 100, TOL_WIDTH_RATIO * 100, r_width))
    lines.append("顶面高宽比  %.3f，规范 %.3f，偏差 %+.1f%%（允许 ±%.0f%%）  %s"
                 % (height / width, aspect, da * 100, TOL_ASPECT_RATIO * 100, r_aspect))
    lines.append("形状误差    %.2f（允许 ≤ %.2f，按 %s Angle=%g 比较）  %s"
                 % (shape_err, MAX_SHAPE_ERROR, SHAPE_NAME.get(typ, "?"), angle, r_shape))
    lines.append("台身最低点  第 %.0f 行，裁切线第 %d 行  %s" % (bottom, CANVAS_H - BOTTOM_CUT, r_bottom))
    # 实测值（规范画布坐标），--write-meta 时写进 PlatformArtMeta.json，游戏按实测中心和宽度对齐。
    notes_measure = {"cx": cx, "cy": cy, "width": width}
    # 不透明内容的包围盒（规范画布坐标）：游戏只画这块区域，透明部分不参与渲染，减少填充开销。
    # 只统计底部裁切线以上、透明度 > 10 的像素（AI 水印透明度约 7，且在裁切区内）。
    cut_row = int(round((CANVAS_H - BOTTOM_CUT) / k))
    alpha_box = im.getchannel("A").crop((0, 0, W, min(H, cut_row))).point(lambda v: 255 if v > 10 else 0).getbbox()
    if alpha_box:
        l, t, r, b = alpha_box
        pad = 4
        notes_measure["box"] = (max(0, l - pad) * k, max(0, t - pad) * k,
                                min(W, r + pad) * k, min(H, b + pad) * k)
    analyze.last_measure = notes_measure
    if r_center != "合格" or r_width != "合格":
        s = TOP_WIDTH / width
        lines.append("修正参考    以图片左上角为原点等比缩放 ×%.3f，再移动 (%+.0f, %+.0f) 像素"
                     % (s, ANCHOR_X - cx * s, ANCHOR_Y - cy * s))

    if r_center == "不合格":
        errors.append("顶面中心偏差超出允许范围")
    if r_width == "不合格":
        errors.append("顶面宽度偏差超出允许范围")
    if r_aspect == "不合格":
        errors.append("顶面高宽比偏差超出允许范围，AI 视角偏%s，需要重新出图" % ("高" if da > 0 else "低"))
    if r_shape == "不合格":
        errors.append("顶面形状或朝向与配置 Typ=%d / Angle=%g 不符" % (typ, angle))
    if r_bottom == "不合格":
        errors.append("台身伸进底部裁切区，加载时会被裁掉一截")

    # 对照图：只写到 ArtCheck/，不改原图
    os.makedirs(OUT_DIR, exist_ok=True)
    view = work.resize((max(1, round(W * k)), CANVAS_H)) if k != 1 else work
    bg = Image.new("RGBA", (max(CANVAS_W, view.size[0]), CANVAS_H), (40, 40, 48, 255))
    bg.alpha_composite(view)
    d = ImageDraw.Draw(bg)
    outline = spec_polygon_on_canvas(typ, angle, basis)
    d.line(outline + [outline[0]], fill=(255, 0, 0, 255), width=5)
    d.ellipse([ANCHOR_X - 8, ANCHOR_Y - 8, ANCHOR_X + 8, ANCHOR_Y + 8], outline=(255, 0, 0, 255), width=4)
    d.rectangle([face["left"] * k, face["top"] * k, face["right"] * k, face["bottom"] * k],
                outline=(0, 255, 0, 255), width=3)
    d.line([0, CANVAS_H - BOTTOM_CUT, bg.size[0], CANVAS_H - BOTTOM_CUT], fill=(255, 200, 0, 255), width=3)
    # 资源路径可能带子目录（如 pf/pf_1_1），对照图平铺输出到 ArtCheck 下，文件名用下划线连接。
    safe_label = label.replace("/", "_").replace("\\", "_")
    bg.convert("RGB").save(os.path.join(OUT_DIR, safe_label + ".png"))
    return lines, errors, notes


# ============================================================ 入口

def load_targets(cfg):
    targets = {}
    for p in load_json("PlatformConfig.json").get("items", []):
        name = (p.get("PhotoPath") or "").strip()
        if name:
            targets[name] = (int(p.get("Typ", 1)), float(p.get("Angle", 0)))
    gold = (cfg.get("goldPlatformPath") or "").strip()
    if gold:
        targets[gold] = (int(cfg.get("goldPlatformTyp", 2)), float(cfg.get("goldPlatformAngle", 45)))
    return targets


def main(argv=None):
    parser = argparse.ArgumentParser(description="台子贴图出图规范检查：测量每张图相对规范的偏差（只读，不修改任何图片）")
    parser.add_argument("items", nargs="*",
                        help="资源名（如 pf_2_6，从 Resources/UI 读取）或任意图片路径（如 D:/AI/新台子.png）；不填则检查全部被配置引用的贴图")
    parser.add_argument("--typ", type=int, choices=(1, 2, 3), help="形状 1 圆 / 2 正方形 / 3 等边三角形（不填则按资源名从配置查）")
    parser.add_argument("--angle", type=float, help="摆放角度（不填则从配置查；查不到时 圆 0 / 正方形 45 / 三角形 60）")
    parser.add_argument("--write-meta", action="store_true",
                        help="把每张图实测的顶面中心和宽度写入 Assets/Resources/Config/PlatformArtMeta.json，"
                             "游戏按实测值对齐落点中心（不修改图片）")
    args = parser.parse_args(argv)

    cfg = load_json("ConstConfig.json")
    basis = camera_basis(cfg)
    targets = load_targets(cfg)
    legacy = legacy_names()

    jobs = []
    for item in (args.items or sorted(targets)):
        is_file = os.path.splitext(item)[1].lower() in (".png", ".jpg", ".jpeg", ".webp") or os.path.isfile(item)
        name = os.path.splitext(os.path.basename(item))[0] if is_file else item
        path = item if is_file else os.path.join(UI_DIR, item + ".png")
        typ, angle = targets.get(name, (None, None))
        typ = args.typ or typ
        if typ is None:
            print("[跳过]   %s：配置里查不到形状，请用 --typ 指定" % item)
            continue
        if args.angle is not None:
            angle = args.angle
        elif angle is None:
            angle = {1: 0.0, 2: 45.0, 3: 60.0}[typ]
        jobs.append((name, path, typ, angle))

    failed = 0
    measured = []
    for name, path, typ, angle in jobs:
        lines, errors, notes = analyze(path, name, typ, angle, basis)
        m = analyze.last_measure
        if m is not None and path.startswith(UI_DIR):
            item = {
                "PhotoPath": name,
                "AnchorX": round(m["cx"] / CANVAS_W, 5),
                "AnchorY": round(m["cy"] / CANVAS_H, 5),
                "WidthRatio": round(m["width"] / CANVAS_W, 5),
            }
            if "box" in m:
                l, t, r, b = m["box"]
                item.update({
                    "CropLeft": round(l / CANVAS_W, 5),
                    "CropTop": round(t / CANVAS_H, 5),
                    "CropRight": round(r / CANVAS_W, 5),
                    "CropBottom": round(b / CANVAS_H, 5),
                })
            measured.append(item)
        tag = "（SpriteFactory.LegacyMeta 中仍有这张图的旧数据）" if name in legacy else ""
        print("%s %s %s%s" % ("[不合格]" if errors else "[合格]  ", name, SHAPE_NAME.get(typ, "?"), tag))
        for line in lines:
            print("    " + line)
        for e in errors:
            print("    × " + e)
        for n in notes:
            print("    · " + n)
        if not errors and name in legacy:
            print("    -> 已合规，删除 SpriteFactory.LegacyMeta 中这张图的那一行，游戏才会按规范显示")
        failed += 1 if errors else 0

    print("\n共 %d 张，合格 %d，不合格 %d。对照图（红线 = 规范顶面，绿框 = 识别到的顶面）在 %s"
          % (len(jobs), len(jobs) - failed, failed, OUT_DIR))
    if args.write_meta:
        write_art_meta(measured)
    sys.exit(1 if failed else 0)


def write_art_meta(measured):
    """合并写入 PlatformArtMeta.json：本次测到的图覆盖旧记录，其余记录保留。"""
    path = os.path.join(CONFIG_DIR, "PlatformArtMeta.json")
    old = {}
    if os.path.exists(path):
        try:
            with open(path, "r", encoding="utf-8") as f:
                for it in json.load(f).get("items", []):
                    old[it.get("PhotoPath")] = it
        except (ValueError, OSError):
            old = {}
    for it in measured:
        old[it["PhotoPath"]] = it
    items = [old[k] for k in sorted(old)]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"items": items}, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print("已写入 %s（%d 条，本次更新 %d 条）" % (rel(path), len(items), len(measured)))


if __name__ == "__main__":
    main()
