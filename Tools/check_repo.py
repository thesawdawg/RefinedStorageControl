#!/usr/bin/env python3
"""Check that the tracked files are safe to publish: valid XML, no built or game files, no private data.

Needs only Python and git, so it also runs where the game is not installed. It cannot recognise game code that
was pasted into a source file.
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
# Built here or taken from the game. Neither belongs in git.
FORBIDDEN_SUFFIXES = frozenset({".7z", ".dll", ".exe", ".pdb", ".rar", ".zip"})
PRIVATE: dict[str, re.Pattern[bytes]] = {
    "home folder": re.compile(rb"/home/[a-z]|:\\{1,2}Users\\{1,2}[a-z]", re.IGNORECASE),
    "Epic account": re.compile(rb"EOS_[0-9a-f]{8}|\b0002[0-9a-f]{28}\b", re.IGNORECASE),
    "Steam account": re.compile(rb"\b7656119\d{10}\b"),
    "email address": re.compile(rb"\w@(gmail|hotmail|icloud|outlook|proton|protonmail|yahoo)\.", re.IGNORECASE),
    "access key": re.compile(rb"-----BEGIN [A-Z ]*PRIVATE KEY|\bgh[oprsu]_[A-Za-z0-9]{30}"),
}
PUBLIC_EMAIL = re.compile(r"(.+@users\.)?noreply(@|\.)github\.com")


def git(*arguments: str) -> str:
    """Run git in this repository.

    Args:
        arguments: Git arguments.

    Returns:
        What it printed.
    """
    return subprocess.run(["git", "-C", str(REPO), *arguments], capture_output=True, text=True, check=True).stdout


def file_problems(name: str, content: bytes) -> list[str]:
    """Check one file.

    Args:
        name: Path inside the repository.
        content: The file's bytes.

    Returns:
        What is wrong with it. The private text itself is left out, because logs on GitHub are public.
    """
    problems = [f"{name}: built and game files do not belong in git"] if Path(name).suffix.lower() in FORBIDDEN_SUFFIXES else []
    # Text in Windows programs has a zero after each letter.
    text = content.replace(b"\0", b"")
    for kind, pattern in PRIVATE.items():
        found = pattern.search(text)
        if found:
            line = text.count(b"\n", 0, found.start()) + 1
            problems.append(f"{name}:{line}: contains a private {kind}")
    if name.endswith(".xml"):
        try:
            ElementTree.fromstring(content)
        except ElementTree.ParseError as error:
            problems.append(f"{name}: invalid XML, {error}")
    return problems


def commit_problems(commits: str) -> list[str]:
    """Check that commits do not publish a private email address.

    Args:
        commits: Git range, such as "main..HEAD".

    Returns:
        The commits that do.
    """
    lines = (line.split() for line in git("log", "--format=%h %ae %ce", commits).splitlines())
    return [f"commit {commit}: uses an address that is not GitHub's no-reply address"
            for commit, *emails in lines if not all(PUBLIC_EMAIL.fullmatch(email) for email in emails)]


def main() -> int:
    """Check the repository.

    Returns:
        Process exit code.
    """
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--commits", metavar="RANGE", help='also check the email addresses of these commits, such as "main..HEAD"')
    options = parser.parse_args()
    # A tracked file can be missing while its deletion is not committed yet.
    names = [name for name in git("ls-files", "-z").split("\0") if name and (REPO / name).is_file()]
    problems = [problem for name in names for problem in file_problems(name, (REPO / name).read_bytes())]
    if options.commits:
        problems += commit_problems(options.commits)
    print("\n".join(problems) or f"PASS: {len(names)} files checked.")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
