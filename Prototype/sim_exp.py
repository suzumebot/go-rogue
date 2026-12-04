import asyncio, json, sys, random, time
from playwright.async_api import async_playwright
BOT = open('/home/claude/proto/bot.js').read()
EXP = sys.argv[1]; OUT = sys.argv[2]; WORKERS = 2
async def newpage(b):
    pg = await b.new_page(viewport={'width':800,'height':600})
    await pg.goto('file:///home/claude/proto/index.html')
    await pg.evaluate('(s)=>__ev(s)', BOT)
    return pg
async def main():
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
        pg0 = await newpage(b)
        info = await pg0.evaluate("""()=>__ev(`JSON.stringify({cards:Object.fromEntries(Object.entries(CARDS).map(([k,c])=>[k,{owner:c.owner,rar:c.rar,ch:c.ch||0,fixed:!!c.fixed,name:c.name,acquire:c.acquire||''}])), chapters:CHAPTERS.map(c=>({size:c.size,cpus:[...c.normals,...c.elites,...c.bosses]})), chars:CHARACTERS.map(c=>({key:c.key,fixed:c.fixed})), rw:RAR_WEIGHTS})`)""")
        info = json.loads(info)
        cards, chapters, chars = info['cards'], info['chapters'], info['chars']
        jobs = []
        rnd = random.Random(7)
        if EXP in ('chars','bosses'):
            for c in chars:
                own = [k for k,v in cards.items() if v.get('owner')==c['key'] and not v['fixed']]
                shared = [k for k,v in cards.items() if v.get('owner')=='shared']
                starters = [k for k in own if cards[k]['rar']==1 and cards[k]['ch']==0]
                for ch in (range(3) if EXP=='chars' else range(4)):
                    cpulist = chapters[ch]['cpus'] if EXP=='chars' else ({0:['kuiuchi'],1:[],2:[],3:[]}[ch])
                    for cpu in cpulist:
                        for rep in range(6 if EXP=='chars' else 10):
                            deck = ['normal']*8 + [c['fixed'], rnd.choice(starters)]
                            for r in range([2,5,8,10][ch]):
                                pool = own if rnd.random() < 2/3 else shared
                                pool = [k for k in pool if cards[k]['ch'] <= ch and cards[k]['rar']>=1]
                                w = [info['rw'][ch][cards[k]['rar']] for k in pool]
                                if sum(w)==0: continue
                                deck.append(rnd.choices(pool, w)[0])
                            jobs.append({'chara':c['key'],'deck':deck,'cpu':cpu,'ch':ch,'diff':1,'tag':f"{c['key']}|ch{ch}"})
        else:  # stones
            for c in chars:
                own = [k for k,v in cards.items() if v.get('owner')==c['key'] and not v['fixed']] + ['normal']
                if c['key']=='mason': own += [k for k,v in cards.items() if v.get('owner')=='shared']
                for k in own:
                    for ch in (1,2):
                        if cards.get(k,{'ch':0})['ch'] > ch: continue
                        for cpu in chapters[ch]['cpus']:
                            for rep in range(4 if ch==1 else 3):
                                jobs.append({'chara':c['key'],'deck':['normal']*8+[c['fixed'],k,k],'cpu':cpu,'ch':ch,'diff':1,'tag':f"{c['key']}|{k}|ch{ch}"})
        print('jobs', len(jobs), flush=True)
        q = asyncio.Queue()
        for j in jobs: q.put_nowait(j)
        f = open(OUT, 'w'); done = [0]; t0 = time.time()
        async def worker(pg):
            while not q.empty():
                j = await q.get()
                try:
                    r = await pg.evaluate('(o)=>botBattle(o)', j)
                except Exception as e:
                    r = {'error': str(e)[:200]}
                    pg2 = await newpage(b); await pg.close(); pg = pg2
                r.update({'tag': j['tag'], 'cpu': j['cpu'], 'ch': j['ch'], 'chara': j['chara'], 'deck': j['deck']})
                f.write(json.dumps(r, ensure_ascii=False)+'\n'); f.flush()
                done[0] += 1
                if done[0] % 50 == 0: print(done[0], round(time.time()-t0), flush=True)
        pgs = [pg0] + [await newpage(b) for _ in range(WORKERS-1)]
        await asyncio.gather(*[worker(pg) for pg in pgs])
        f.close(); await b.close()
asyncio.run(main())
