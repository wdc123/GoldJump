"""
生成游戏字体：从思源黑体（Noto Sans SC，SIL OFL 1.1）里只保留游戏要用的字符，输出 Assets/Resources/Fonts/GameFont.otf。

保留的字符：
  - 游戏代码（Assets/Script/**/*.cs）和配置表（Excel/*.xlsx）里出现过的全部字符；
  - 3755 个一级常用汉字（GB2312 一级），改配置文字时一般不用重新生成字体；
  - 英文、数字、常用中英文标点。

用法（项目根目录）：
  python tool.py font [源字体路径，默认 tools/fonts/NotoSansSC-Regular.otf]
改了界面文字或配置表、出现了字体里没有的生僻字时，重新运行一次即可。
依赖：pip install fonttools openpyxl
"""
import glob
import os
import sys

import openpyxl
from fontTools import subset

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # tools/ 的上一级 = Unity 项目根目录
DEFAULT_SOURCE = os.path.join(ROOT, "tools", "fonts", "NotoSansSC-Regular.otf")
OUTPUT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "GameFont.otf")


def gb2312_level1():
    chars = []
    for hi in range(0xB0, 0xD8):
        for lo in range(0xA1, 0xFF):
            try:
                chars.append(bytes([hi, lo]).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    return chars


def used_chars():
    chars = set()
    for path in glob.glob(os.path.join(ROOT, "Assets", "Script", "**", "*.cs"), recursive=True):
        with open(path, encoding="utf-8-sig") as f:
            chars.update(f.read())
    for path in glob.glob(os.path.join(ROOT, "Excel", "*.xlsx")):
        if os.path.basename(path).startswith("~$"):
            continue
        for sheet in openpyxl.load_workbook(path, data_only=True).worksheets:
            for row in sheet.iter_rows(values_only=True):
                for cell in row:
                    if cell is not None:
                        chars.update(str(cell))
    return chars


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    source = argv[0] if argv else DEFAULT_SOURCE
    if not os.path.exists(source):
        sys.exit("找不到源字体：" + source)

    chars = used_chars()
    chars.update(gb2312_level1())
    chars.update(chr(c) for c in range(0x20, 0x7F))            # 英文、数字、英文标点
    chars.update(chr(c) for c in range(0x3000, 0x3040))        # 中文标点
    chars.update(chr(c) for c in range(0xFF00, 0xFF5F))        # 全角字符
    chars.update("·×÷—…‘’“”～￥%")
    chars = sorted(c for c in chars if ord(c) >= 0x20)

    options = subset.Options()
    options.name_IDs = ["*"]            # 保留字体名称和版权信息（OFL 要求）
    options.name_languages = ["*"]
    options.layout_features = ["*"]
    options.notdef_outline = True
    options.hinting = False
    font = subset.load_font(source, options)
    subsetter = subset.Subsetter(options)
    subsetter.populate(text="".join(chars))
    subsetter.subset(font)

    os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
    subset.save_font(font, OUTPUT, options)
    cmap = font.getBestCmap()
    missing = [c for c in used_chars() if ord(c) >= 0x80 and ord(c) not in cmap and not c.isspace()]
    print("已生成 %s（%d 个字符，%.2f MB）" % (os.path.relpath(OUTPUT, ROOT), len(chars), os.path.getsize(OUTPUT) / 1048576))
    if missing:
        print("源字体里没有这些字符（会显示为方框）：" + "".join(sorted(set(missing))))


if __name__ == "__main__":
    main()
