#!/usr/bin/env python3
"""String tools for the mod. See docs/strings.md.

  loc.py check [area ...]              check code, tables and translations
  loc.py todo [--lang de] [area ...]   what is still untranslated, or made from an older English
  loc.py record [--lang de]            remember the English each translation was made from
"""
import argparse
import sys
from pathlib import Path

import check
import sources
from tables import Project


def main(argv=None, report=print):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", default=Path(__file__).resolve().parents[2], help="project folder, for trial runs")
    commands = parser.add_subparsers(dest="command", required=True)

    c = commands.add_parser("check", help="check everything; fails on errors")
    c.add_argument("areas", nargs="*")

    c = commands.add_parser("todo", help="list what is untranslated")
    c.add_argument("areas", nargs="*")
    c.add_argument("--lang", action="append", default=[], help="only this language")
    c.add_argument("--out", help="write language, area, key and English text to this JSON file")
    c.add_argument("--same", action="store_true", help="list translations identical to English instead")

    c = commands.add_parser("record", help="remember the English each translation was made from")
    c.add_argument("--lang", action="append", default=[], help="only this language")
    c.add_argument("--keep", action="append", default=[], metavar="KEY",
                   help="the translation still fits although the English changed")

    a = parser.parse_args(argv)
    project = Project(a.root)
    if a.command == "check":
        return check.run(project, a.areas, report)
    if a.command == "record":
        return sources.run(project, a.lang, a.keep, report)
    return check.run_todo(project, a.lang, a.areas, report, a.out, a.same)


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):  # Windows consoles and pipes default to a code page
        stream.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main())
