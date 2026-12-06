# 試作（Prototype/index.html）をブラウザで開き、プレイヤーの手番の照合用の答え（match_vectors.json）を作る。
#   python3 Tools/Vectors/gen_match.py
# 要るもの: Python の playwright（pip install playwright と playwright install chromium）
# 試作のルールを直したときだけ作り直す（ふだんは作り直さない）。
import asyncio, json, os, sys
from playwright.async_api import async_playwright

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
COUNT = int(sys.argv[1]) if len(sys.argv) > 1 else 600
GEN = open(os.path.join(HERE, "gen_match.js"), encoding="utf-8").read()
BODY = GEN + r"""
window.setTimeout = ((st) => (f, t) => (f === cpuTurn ? 0 : st(f, t)))(window.setTimeout);
return JSON.stringify(GEN.make(%d));
""" % COUNT

async def main():
    async with async_playwright() as p:
        chrome = "/usr/bin/google-chrome"
        b = await p.chromium.launch(**({"executable_path": chrome} if os.path.exists(chrome) else {}), args=["--no-sandbox"])
        pg = await b.new_page(viewport={"width": 1280, "height": 800}); errs = []
        pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.goto("file://" + os.path.join(ROOT, "Prototype", "index.html"))
        await pg.click('[data-s="1"]'); await pg.click("#start"); await pg.wait_for_timeout(200)
        while await pg.evaluate("()=>!document.querySelector('#modal').hidden"):
            if await pg.query_selector("#modal [data-k]"): await pg.click("#modal [data-k]")
            else: await pg.click("#modal .mbtns button.main")
            await pg.wait_for_timeout(150)
        await pg.click("#map .node:not([disabled])"); await pg.wait_for_timeout(300)
        await pg.evaluate("(b)=>{window.__body=b}", BODY)
        text = await pg.evaluate('()=>__ev("(function(){"+window.__body+"})()")')
        await b.close()
    data = json.loads(text)
    with open(os.path.join(HERE, "match_vectors.json"), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    acts = {}
    for s in data:
        for st in s["steps"]:
            acts[st["a"]["t"]] = acts.get(st["a"]["t"], 0) + 1
    print(f"局面 {len(data)}、手 {sum(acts.values())} {acts}")
    if errs: print("ページのエラー:", errs)

asyncio.run(main())
