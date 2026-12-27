#!/usr/bin/env python3
import json,pathlib,re
def unique_pairs(items):
    result={}
    for key,value in items:
        if key in result: raise ValueError(f'Duplicate locale key: {key}')
        result[key]=value
    return result
root=pathlib.Path(__file__).resolve().parents[1]
locales={p.stem:json.loads(p.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_pairs) for p in (root/'src/Rovunet.Desktop/Locales').glob('*.json')}
expected=set(locales['en'])
desktop=root/'src/Rovunet.Desktop'
codes=re.findall(r'new\("([a-z]{2}(?:-[A-Z]{2})?)",', (desktop/'Languages.cs').read_text(encoding="utf-8-sig"))
assert len(codes)==len(set(codes)) and set(codes)==set(locales), set(codes)^set(locales)
assert {'en','fa','ru','zh-CN'}<=set(codes)

for name,values in locales.items():
    assert set(values)==expected,(name,set(values)^expected)
    for key,text in values.items():
        slots=lambda t:sorted(re.findall(r'\{\d+\}',t))
        assert slots(text)==slots(locales['en'][key]),(name,key)
    assert all(isinstance(s,str) and s.strip() for s in values.values()),name
used=set()
for p in (root/'src/Rovunet.Desktop').glob('*.cs'):
    used|=set(re.findall(r'(?:L\.Text|Button|Dialog|MenuAction|IconButton|Field|Meta|Nav|Metric)\("([A-Z_]+)"',p.read_text(encoding="utf-8-sig")))
assert used<=expected,used-expected
print(f'{len(codes)} locales: {len(expected)} nonempty keys each; {len(used)} literal UI keys checked')
