import re,csv,io
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from analyze import analyze
text=(Path(__file__).resolve().parents[1]/'src/HydroTrace/Trace.cs').read_text()
columns=re.search(r'WriteLine\("(seq,.*?)"\)',text)[1].split(',')
assert len(columns)==26
s=io.StringIO()
writer=csv.DictWriter(s,columns)
writer.writeheader()
for i,t in enumerate([280,279,280],1):
    row=dict(sync=i,dt=.2 if i!=2 else 0,speed=0,scale=1)
    writer.writerow(dict(row,event='ready',processed=1))
    row.update(item=1,handle=3,element='Water',kg=5,shc=4.179)
    writer.writerow(dict(row,event='return',returned_K=t,deltaKJ=-1))
    if i==1:
        row.update(absorbing=1)
        writer.writerow(dict(row,event='mass.before'))
        row.update(kg=4.99)
        writer.writerow(dict(row,event='changed'))
        writer.writerow(dict(row,event='changed'))
        writer.writerow(dict(row,event='send',msg_K=280))
s.seek(0)
out=analyze(csv.DictReader(s))
c=out[1,'0','1','Water']
assert c['ABA_with_send']==1 and abs(c['used_kg']-.01)<1e-10 and c['equal_return']==1
assert out[1,'0','1','sync']['zero']==1
print('synthetic trace OK')
