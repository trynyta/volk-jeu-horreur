# Recherche BlenderKit (matériaux gratuits) et téléchargement des vignettes pour choisir.
import json, os, sys, urllib.request, urllib.parse
OUT = os.path.join(os.path.dirname(__file__), '..', 'bk', '_thumbs')
os.makedirs(OUT, exist_ok=True)
QUERIES = json.load(open(sys.argv[1], encoding='utf-8'))
N = int(sys.argv[2]) if len(sys.argv) > 2 else 4
def get(url):
    req = urllib.request.Request(url, headers={'User-Agent': 'blenderkit-client'})
    return urllib.request.urlopen(req, timeout=60).read()
index = {}
for slug, q in QUERIES.items():
    url = 'https://www.blenderkit.com/api/v1/search/?query=' + urllib.parse.quote(f'asset_type:material is_free:true {q}') + f'&page_size={N}'
    try:
        d = json.loads(get(url))
    except Exception as e:
        print('ERR', slug, e); continue
    index[slug] = []
    for i, r in enumerate(d['results']):
        files = {f['fileType']: f['downloadUrl'] for f in r['files']}
        th = r.get('thumbnailSmallUrl') or r.get('thumbnailMiddleUrl')
        p = os.path.join(OUT, f'{slug}_{i}.jpg')
        try:
            if th: open(p, 'wb').write(get(th))
        except Exception as e: print('thumb err', e)
        index[slug].append({'name': r['name'], 'id': r['assetBaseId'], 'files': files, 'thumb': p})
        print(slug, i, r['name'], list(files.keys()))
json.dump(index, open(os.path.join(OUT, 'index.json'), 'w'), indent=1)
