# 石のテストを全部動かす:  python3 tests/run.py   （先に python3 build.py）
import asyncio, json, os, sys
from playwright.async_api import async_playwright
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = "".join(open(os.path.join(HERE, f), encoding="utf-8").read() + "\n" for f in ["helpers.js", "cases.js", "smoke.js"])
RUNNER = SRC + r"""
window.setTimeout = ((st) => (f, t) => (f === cpuTurn ? 0 : st(f, t)))(window.setTimeout);
const res = [];
for (const c of CASES) {
  let fails;
  try { c.run(T); fails = T._take(); } catch (e) { fails = ["エラー: " + e.message]; T._take(); }
  res.push({ name: c.name, fails });
}
return JSON.stringify(res);
"""
async def main():
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path="/usr/bin/google-chrome", args=["--no-sandbox"])
        pg = await b.new_page(viewport={"width": 1280, "height": 800}); errs = []
        pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.goto("file://" + os.path.join(HERE, "..", "index.html"))
        await pg.click('[data-s="1"]'); await pg.click("#start"); await pg.wait_for_timeout(200)
        while await pg.evaluate("()=>!document.querySelector('#modal').hidden"):
            if await pg.query_selector("#modal [data-k]"): await pg.click("#modal [data-k]")
            else: await pg.click("#modal .mbtns button.main")
            await pg.wait_for_timeout(150)
        await pg.click("#map .node:not([disabled])"); await pg.wait_for_timeout(300)
        await pg.evaluate("(b)=>{window.__body=b}", RUNNER)
        res = json.loads(await pg.evaluate('()=>__ev("(function(){"+window.__body+"})()")'))
        await b.close()
    bad = [r for r in res if r["fails"]]
    for r in res:
        print(("NG " if r["fails"] else "OK ") + r["name"])
        for f in r["fails"]: print("     - " + f)
    if errs: print("ページのエラー:", errs)
    print(f"\n{len(res) - len(bad)}/{len(res)} 件 OK")
    sys.exit(1 if bad or errs else 0)
asyncio.run(main())
