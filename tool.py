"""
GoldJump 工具统一入口（在项目根目录运行）。

  python tool.py config                     Excel 配置表 → Assets/Resources/Config/*.json + ConstConfig.cs
  python tool.py art                        检查台子贴图是否符合《台子出图规范.md》（只读）
  python tool.py art pf/pf_2_6              只检查指定贴图；也可以传任意图片路径，配 --typ 指定形状
  python tool.py art --write-meta           检查并写入 PlatformArtMeta.json（贴图实测中心、宽度、裁剪框）
  python tool.py font                       生成随包中文字体 Assets/Resources/Fonts/GameFont.otf
  python tool.py all                        依次执行 config → art --write-meta → font（改完表或换了贴图后跑这一条）

每个子命令的详细参数：python tool.py <子命令> -h
依赖：pip install openpyxl pillow fonttools

实现分别在 tools/ 下：excel_import.py、check_platform_art.py、build_font.py。
"""
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(ROOT, "tools"))

USAGE = __doc__


def run(name, func, argv):
    """调用子命令，统一把 sys.exit 的返回码转成整数。"""
    print(("==== %s %s" % (name, " ".join(argv))).rstrip())
    try:
        result = func(argv)
    except SystemExit as e:
        code = e.code
        if code is None:
            return 0
        return code if isinstance(code, int) else 1
    return 0 if result is None or result is True else (1 if result is False else int(result))


def cmd_config(argv):
    import excel_import
    return run("config", excel_import.main, argv)


def cmd_art(argv):
    import check_platform_art
    return run("art", check_platform_art.main, argv)


def cmd_font(argv):
    import build_font
    return run("font", build_font.main, argv)


def cmd_all(argv):
    if argv:
        print("all 不接受额外参数")
        return 2
    # 字体要收集配置表里的文字，所以放在最后；贴图检查不合格不阻断后续步骤，但最终返回失败。
    results = [
        ("config", cmd_config([])),
        ("art", cmd_art(["--write-meta"])),
        ("font", cmd_font([])),
    ]
    print("\n==== 汇总")
    for name, code in results:
        print("  %-6s %s" % (name, "成功" if code == 0 else "失败（返回码 %s）" % code))
    return 0 if all(code == 0 for _, code in results) else 1


COMMANDS = {
    "config": cmd_config,
    "art": cmd_art,
    "font": cmd_font,
    "all": cmd_all,
}


def main():
    if len(sys.argv) < 2 or sys.argv[1] in ("-h", "--help", "help"):
        print(USAGE)
        return 0
    command = sys.argv[1]
    if command not in COMMANDS:
        print("未知子命令：%s\n%s" % (command, USAGE))
        return 2
    return COMMANDS[command](sys.argv[2:])


if __name__ == "__main__":
    sys.exit(main())
