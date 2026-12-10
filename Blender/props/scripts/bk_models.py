# Recherche de modèles 3D GRATUITS BlenderKit : vignettes + index (pour choisir), puis téléchargement.
# py bk_models.py search "<requête>" <slug> [n]     -> Blender/assets/bk_models/_thumbs/<slug>_<i>.jpg + index.json
# py bk_models.py get <slug> <i>                      -> Blender/assets/bk_models/<slug>.blend
import json, os, sys, urllib.request, urllib.parse, uuid
BASE = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'assets', 'bk_models'))
TH = os.path.join(BASE, '_thumbs'); os.makedirs(TH, exist_ok=True)
IDX = os.path.join(TH, 'index.json')
idx = json.load(open(IDX)) if os.path.exists(IDX) else {}
def get(url):
    req = urllib.request.Request(url, headers={'User-Agent': 'blenderkit-client'})
    return urllib.request.urlopen(req, timeout=120).read()
if sys.argv[1] == 'search':
    q, slug = sys.argv[2], sys.argv[3]; n = int(sys.argv[4]) if len(sys.argv) > 4 else 6
    url = 'https://www.blenderkit.com/api/v1/search/?query=' + urllib.parse.quote(f'asset_type:model is_free:true {q}') + f'&page_size={n}'
    d = json.loads(get(url)); idx[slug] = []
    for i, r in enumerate(d['results']):
        files = {f['fileType']: f['downloadUrl'] for f in r['files']}
        th = r.get('thumbnailMiddleUrl') or r.get('thumbnailSmallUrl')
        p = os.path.join(TH, f'{slug}_{i}.jpg')
        try:
            if th: open(p, 'wb').write(get(th))
        except Exception as e: print('thumb err', e)
        lic = r.get('license'); polys = (r.get('dictParameters') or {}).get('faceCount')
        idx[slug].append({'name': r['name'], 'id': r['assetBaseId'], 'files': files, 'license': lic, 'faces': polys, 'author': (r.get('author') or {}).get('fullName')})
        print(slug, i, r['name'], lic, 'faces', polys, list(files.keys()))
    json.dump(idx, open(IDX, 'w'), indent=1)
else:
    slug, i = sys.argv[2], int(sys.argv[3]); it = idx[slug][i]
    url = it['files'].get('blend')
    info = json.loads(get(url + '?scene_uuid=' + str(uuid.uuid4())))
    data = get(info['filePath'])
    out = os.path.join(BASE, slug + '.blend'); open(out, 'wb').write(data)
    print('OK', slug, it['name'], len(data) // 1024, 'KB', out)
