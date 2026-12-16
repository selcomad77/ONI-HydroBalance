import csv
def read(f):
    out=[]
    with open(f,encoding='utf-8-sig') as src:
        for r in csv.DictReader(src):
            if r['event']=='begin': out.append(dict(r,items={}))
            if not r['item']:continue
            items=out[-1]['items']
            if r['event']=='return': items[r['item']]=dict(r,send=[],inflow=[],used=0)
            if r['item'] not in items:continue
            a=items[r['item']]
            if r['event']=='in': a['inflow'].append((float(r['in_kg']),float(r['in_K'])))
            if r['event']=='send': a['send'].append(r)
            if r['event']=='mass.before' and r['absorbing']=='1':a['before']=float(r['kg'])
            if r['event']=='changed' and 'before' in a:a['used']+=a.pop('before')-float(r['kg'])
    return out
