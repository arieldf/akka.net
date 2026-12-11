"""Preview one proposed pull request, or publish it from an existing GitHub fork."""
import argparse
import json
from pathlib import Path
import re
import shlex
import subprocess

ROOT = Path(__file__).resolve().parent
MANIFEST = json.loads((ROOT / "manifest.json").read_text())
TOPICS = {topic["id"]: topic for topic in MANIFEST["proposals"]}


def read(*args):
    return subprocess.check_output(args, text=True).strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("topic", choices=TOPICS)
    parser.add_argument("--fork", required=True, help="GitHub fork in OWNER/REPOSITORY form")
    parser.add_argument("--publish", action="store_true", help="Push one topic and open its PR")
    args = parser.parse_args()
    upstream = MANIFEST["repository"]
    if not re.fullmatch(r"[A-Za-z0-9-]+/[A-Za-z0-9_.-]+", args.fork) or args.fork.lower() == upstream.lower():
        parser.error("Provide a fork distinct from the upstream repository.")

    topic = TOPICS[args.topic]
    branch = topic["branch"]
    ref = "refs/heads/" + branch
    if read("git", "rev-parse", ref) != topic["commit"]:
        parser.error("The local branch differs from the reviewed commit.")
    if read("git", "rev-parse", ref + "^") != MANIFEST["baseCommit"]:
        parser.error("The parent differs from the reviewed base.")
    owner = args.fork.split("/")[0]
    push = ["git", "push", f"https://github.com/{args.fork}.git", f"{topic['commit']}:{ref}"]
    create = ["gh", "pr", "create", "--repo", upstream, "--base", MANIFEST["base"],
              "--head", f"{owner}:{branch}", "--title", topic["title"],
              "--body-file", str(ROOT / topic["body"])]
    if not args.publish:
        print(shlex.join(push))
        print(shlex.join(create))
        return

    source = read("gh", "api", "repos/" + args.fork, "--jq", ".source.full_name")
    if source.lower() != upstream.lower():
        parser.error("The specified repository is outside the upstream fork network.")
    existing = read("gh", "pr", "list", "--repo", upstream, "--base", MANIFEST["base"],
                    "--head", branch, "--state", "open", "--json", "headRepositoryOwner,url")
    for pr in json.loads(existing):
        if pr["headRepositoryOwner"]["login"].lower() == owner.lower():
            print(pr["url"])
            return
    subprocess.run(push, check=True)
    subprocess.run(create, check=True)


if __name__ == "__main__":
    main()
