"""
共通部品（go-common）の Packages/ を、このリポジトリの Common/ にコピーして版を上げる。

- 共通部品の版を上げたい時だけ実行する（実行しなければ、Common/ の中身は変わらない）
- コピーのあと、Common/COMMON_VERSION.txt に、go-common の版（VERSION）と git のコミットを書く
- Common/ の中は直接直さない。直したい時は go-common で直して版を上げ、このスクリプトで取り込む
- go-common にないファイルが Common/ に残っている時は、一覧を表示する（消すのは手で）

使い方（このリポジトリ直下で）: python3 Tools/sync_common.py [go-common の場所]
  場所を省くと、このリポジトリと同じ階層の go-common を使う
"""
import os
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC_REPO = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(os.path.dirname(ROOT), "go-common")
SRC = os.path.join(SRC_REPO, "Packages")
DST = os.path.join(ROOT, "Common")


def git_commit(repo):
    try:
        r = subprocess.run(["git", "-C", repo, "rev-parse", "--short", "HEAD"], capture_output=True, text=True)
        commit = r.stdout.strip() or "（不明）"
        r = subprocess.run(["git", "-C", repo, "status", "--porcelain", "Packages"], capture_output=True, text=True)
        if r.stdout.strip():
            commit += "（コミットしていない変更あり）"
        return commit
    except OSError:
        return "（git が見つからない）"


def files_under(top):
    result = set()
    for base, dirs, files in os.walk(top):
        for name in files:
            result.add(os.path.relpath(os.path.join(base, name), top))
    return result


def main():
    if not os.path.isdir(SRC):
        sys.exit("go-common の Packages/ が見つかりません: " + SRC)

    with open(os.path.join(SRC_REPO, "VERSION"), encoding="utf-8") as f:
        version = f.read().strip()

    src_files = files_under(SRC)
    # Unity が作る .meta は go-common にない場合があるので、残っていても知らせない
    leftovers = sorted(p for p in files_under(DST) - src_files
                       if p != "COMMON_VERSION.txt" and not p.endswith(".meta"))

    for rel in sorted(src_files):
        target = os.path.join(DST, rel)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copy2(os.path.join(SRC, rel), target)

    with open(os.path.join(DST, "COMMON_VERSION.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("go-common " + version + "\n")
        f.write("commit " + git_commit(SRC_REPO) + "\n")

    print("取り込み: go-common " + version + "（" + str(len(src_files)) + " ファイル）→ Common/")
    if leftovers:
        print("go-common にないファイルが Common/ に残っています（不要なら手で消してください）:")
        for p in leftovers:
            print("  " + p)


if __name__ == "__main__":
    main()
