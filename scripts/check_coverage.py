#!/usr/bin/env python3
"""Fail when Cobertura line or branch coverage is below the configured floor."""
import argparse
import glob
import os
import sys
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("results", nargs="?", default="TestResults")
    parser.add_argument("--line", type=float, default=87.0)
    parser.add_argument("--branch", type=float, default=79.0)
    args = parser.parse_args()

    files = glob.glob(os.path.join(args.results, "**", "coverage.cobertura.xml"), recursive=True)
    if not files:
        print("No coverage.cobertura.xml found under " + args.results, file=sys.stderr)
        return 2

    report = max(files, key=os.path.getmtime)
    root = ET.parse(report).getroot()
    line_rate = float(root.get("line-rate", "0")) * 100.0
    branch_rate = float(root.get("branch-rate", "0")) * 100.0
    print("Coverage report: " + report)
    print("Line coverage:   %.2f%% (minimum %.2f%%)" % (line_rate, args.line))
    print("Branch coverage: %.2f%% (minimum %.2f%%)" % (branch_rate, args.branch))
    if line_rate < args.line or branch_rate < args.branch:
        print("Coverage gate failed.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
