s=open('shell.html').read()
core=open('core.js').read().split('if (typeof module')[0]
s=s.replace('/*CORE*/',core).replace('/*DATA*/',open('data.js').read()).replace('/*UI*/',open('ui.js').read())
open('index.html','w').write(s)
