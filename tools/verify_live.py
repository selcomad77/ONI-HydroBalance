"""U60 HydroTrace follow-up. Compare raw returns, final writes and mass/energy balances."""
from evidence import read
import csv,sys,itertools
from pathlib import Path
def end(a):
    return float(a['send'][-1]['msg_K'] if a['send'] else a['returned_K'])
def calc(path):
    data=read(path)
    assert all(int(s['sync'])==i+1 and len(s['items'])==2 for i,s in enumerate(data))
    for k in data[0]['items']:
        items=[s['items'][k] for s in data]
        assert len({a['handle'] for a in items})==1 and all(a['processed']=='1' for a in items)
        mat=items[0]['element']
        c=float(items[0]['shc'])
        prev=None
        for scale,group in itertools.groupby(items,key=lambda a:a['scale']):
            rows=list(group)
            d=dict(file=path.stem,element=mat,scale=scale,n=len(rows),steps=0,start_K=end(prev or rows[0]),end_K=end(rows[-1]),added=0,used=0,Q=0,residual_kJ=0,max_K=0,max_mass_error=0,large=0,raw_reversals=0,final_reversals=0,rises=0,unexplained=0,charge=0,corrections=0)
            for a in rows:
                i=int(a['sync'])-1
                d['steps']+=float(a['dt'])>0
                d['used']+=a['used']
                d['added']+=sum(m for m,t in a['inflow'])
                d['corrections']+=sum(r['absorbing']=='0' for r in a['send'])-3*len(a['inflow'])
                if a['inflow']:d['charge']+=1
                if prev is not None:
                    mass=float(prev['kg'])+sum(m for m,t in prev['inflow'])
                    err=mass-prev['used']-float(a['kg'])
                    d['max_mass_error']=max(d['max_mass_error'],abs(err))
                    q=float(a['deltaKJ'])
                    d['Q']+=q
                    t0=end(prev)
                    # Energy in material remaining after prior equal-temperature withdrawal.
                    m=float(a['kg'])
                    balance=(end(a)-t0)*m*c-q*m/mass+sum((end(a)-t)*dm*c for dm,t in a['inflow'])
                    diff=abs(balance)/(c*(m+sum(dm for dm,t in a['inflow'])))
                    d['max_K']=max(d['max_K'],diff)
                    d['residual_kJ']+=balance
                    d['large']+=diff>0.001
                    if end(a)>t0+0.00005:
                        d['rises']+=1
                        d['unexplained']+=not a['inflow'] and q<=0
                    if i>=2:
                        x=items[i-2]
                        if float(x['dt'])>0 and float(prev['dt'])==0 and x['send'] and abs(float(prev['returned_K'])-end(x))>0.00005 and float(prev['deltaKJ'])!=0:
                            d['raw_reversals']+=float(a['returned_K'])==end(x)
                            d['final_reversals']+=end(a)==end(x) and abs(end(prev)-end(x))>0.00005 and not a['inflow']
                prev=a
            yield d
if __name__=='__main__':
    paths=list(map(Path,sys.argv[1:]))
    if not paths: sys.exit('Usage: python verify_live.py TRACE.csv [TRACE.csv ...]')
    allrows=[r for p in paths for r in calc(p)]
    with open('verification.csv','x',newline='') as f:
        w=csv.DictWriter(f,fieldnames=allrows[0]);w.writeheader();w.writerows(allrows)
    for r in allrows:
        if r['element']=='Water':print(*(round(v,6) if isinstance(v,float) else v for v in r.values()))
    for mat in ('Water','Dirt'):
        g=[r for r in allrows if r['element']==mat]
        print(mat,{k:round((max if k.startswith('max') else sum)(r[k] for r in g),10) for k in list(g[0])[3:] if k not in ['start_K','end_K']})
