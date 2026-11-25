# Télécharge les matériaux BlenderKit choisis (résolution 1K si dispo, sinon .blend procédural).
import json, os, sys, urllib.request, uuid
BASE = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', 'bk'))
idx = json.load(open(os.path.join(BASE, '_thumbs', 'index.json')))
picks = json.load(open(sys.argv[1]))
def get(url):
    req = urllib.request.Request(url, headers={'User-Agent': 'blenderkit-client'})
    return urllib.request.urlopen(req, timeout=120).read()
scene = str(uuid.uuid4())
for name, (key, i) in picks.items():
    out = os.path.join(BASE, name + '.blend')
    if os.path.exists(out): print('skip', name); continue
    it = idx[key][i]; f = it['files']
    url = f.get('resolution_1K') or f.get('blend')
    try:
        info = json.loads(get(url + '?scene_uuid=' + scene))
        data = get(info['filePath'])
        open(out, 'wb').write(data)
        print('OK', name, it['name'], len(data)//1024, 'KB')
    except Exception as e:
        print('ERR', name, e)
