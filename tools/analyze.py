import csv,sys,os,collections
from pathlib import Path

def analyze(rows):
    groups=collections.defaultdict(collections.Counter)
    history={}
    last=None
    segment=0
    for r in rows:
        if None in r or r.get('in_K') is None: raise ValueError('incomplete CSV row')
        speed=r['speed'],r['scale']
        if speed!=last:
            segment+=1
            last=speed
            history.clear()
        event=r['event']
        key=(segment,*speed)
        if event=='ready':
            c=groups[key+('sync',)]
            c['positive' if float(r['dt'])>0 else 'zero']+=1
            c['processed']+=int(r['processed'])
        if event=='in':
            groups[key+('Water',)]['in_kg']+=float(r['in_kg'])
        if not r['item']: continue
        c=groups[key+(r['element'],)]
        h=history.setdefault((r['item'],r['handle']),{})
        if event=='return':
            t=float(r['returned_K'])
            if 't' in h and h['sync']+1==int(r['sync']):
                d=t-h['t']
                c['dK']+=d
                c['dkg']+=float(r['kg'])-h['kg']
                c['sensible_kJ']+=float(r['kg'])*float(r['shc'])*d
                if abs(d)>0.00005 and abs(t-h.get('prev',t+1))<0.00002:
                    c['ABA']+=1
                    if abs(t-h.get('prior_send',t+1))<0.00002: c['ABA_with_send']+=1
                h['prev']=h['t']
                h['prior_send']=h.pop('sent',None) if 'sent' in h else t+10000
            else: h.clear()
            h.update(t=t,kg=float(r['kg']),sync=int(r['sync']))
            c['samples']+=1
            if float(r['deltaKJ'])!=0: c['nonzero_Q']+=1
        elif event=='mass.before' and r['absorbing']=='1':
            h['before']=float(r['kg'])
        elif event=='changed' and 'before' in h:
            c['used_kg']+=h.pop('before')-float(r['kg'])
        elif event=='send':
            c['send']+=1
            h['sent']=float(r['msg_K'])
            if r['absorbing']=='1':
                c['absorb_send']+=1
                if h.get('t')==h['sent']: c['equal_return']+=1
    return groups

if __name__=='__main__':
    paths=list(map(Path,sys.argv[1:])) or sorted((Path.home()/'AppData/LocalLow/Klei/Oxygen Not Included/HydroTrace').glob('*.csv'))
    if not paths: sys.exit('No HydroTrace CSV found')
    for path in paths:
        print(path)
        with path.open(encoding='utf-8-sig',newline='') as f:
            for key,counts in analyze(csv.DictReader(f)).items():
                print(*key,' '.join(f'{k}={v:.10g}' for k,v in counts.items()))
