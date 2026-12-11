#!/usr/bin/env python3
"""Print or apply the additive release-ledger resolution during a topic rebase."""
import argparse
import os
from pathlib import Path
import stat
import subprocess
import sys
from tempfile import NamedTemporaryFile

LEDGER = "BREAKING_CHANGES_V1.6.md"


def git(*args):
    return subprocess.check_output(["git", *args], stderr=subprocess.DEVNULL)


def additions(base, side, position):
    count = len(side) - len(base)
    rows = side[position:position + count]
    if (count < 0 or side[:position] != base[:position] or side[position + count:] != base[position:]
            or any(not row.startswith((b"| Proposed |", b"| Merged |")) for row in rows)):
        raise ValueError("The conflict includes changes beyond prepended ledger rows. Review it manually.")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="replace the untouched Git conflict and leave it unstaged")
    args = parser.parse_args()
    root = Path(os.fsdecode(git("rev-parse", "--show-toplevel").rstrip(b"\r\n")))
    base, upstream, topic = [git("show", f":{stage}:{LEDGER}").splitlines(keepends=True) for stage in (1, 2, 3)]
    section = next(i for i, line in enumerate(base) if line.strip() == b"## Changes")
    position = next(i for i in range(section + 1, len(base)) if base[i].startswith(b"|--------")) + 1
    previous = additions(base, upstream, position)
    incoming = additions(base, topic, position)
    rows = list(dict.fromkeys(incoming + previous))
    resolved = b"".join(base[:position] + rows + base[position:])
    if not args.apply:
        sys.stdout.buffer.write(resolved)
        return

    target = root / LEDGER
    current = target.read_bytes()
    try:
        original = git("show", f"AUTO_MERGE:{LEDGER}")
    except subprocess.CalledProcessError as error:
        raise ValueError("Git has no recorded conflict file. Run without --apply to inspect the resolution.") from error
    if current.replace(b"\r\n", b"\n") != original.replace(b"\r\n", b"\n"):
        raise ValueError("The conflict file has been edited. Run without --apply to inspect the proposed resolution.")
    if b"\r\n" in current:
        resolved = resolved.replace(b"\r\n", b"\n").replace(b"\n", b"\r\n")

    with NamedTemporaryFile(dir=root, prefix=".review-ledger-", delete=False) as temporary:
        pending = Path(temporary.name)
    try:
        pending.write_bytes(resolved)
        pending.chmod(stat.S_IMODE(target.stat().st_mode))
        pending.replace(target)
    finally:
        pending.unlink(missing_ok=True)
    print(f"Combined {len(rows)} release rows in {LEDGER}. Review the diff before staging it.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, StopIteration, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(f"Could not resolve the release ledger: {error}")
