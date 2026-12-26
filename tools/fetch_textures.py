"""Downloads the CC0 texture sets from Poly Haven and checks every file against its MD5.

python tools/fetch_textures.py OUTPUT_DIR
Albedo and normal are 4096 x 4096, roughness is 2048 x 2048.
"""
import concurrent.futures as futures
import hashlib
import json
import os
import sys
import urllib.request

OUT = sys.argv[1]
SETS = dict(Concrete='cracked_concrete_wall', Plaster='worn_cracked_plaster', Floor='concrete_floor_worn_001', Tiles='dirty_tiles', Rust='rusty_metal_02',
            Plate='metal_plate', PaintedMetal='rusty_painted_metal', Grate='metal_grate_rusty', Corrugated='rusty_corrugated_iron', Fabric='dirty_carpet',
            Cloth='fabric_pattern_05', Wood='weathered_planks', LabTiles='interior_tiles', BluePlate='blue_metal_plate', Damaged='concrete_floor_damaged_01', Moss='concrete_moss')
MAPS = dict(Albedo=('Diffuse', '4k'), Normal=('nor_gl', '4k'), Roughness=('Rough', '2k'))


def get(url):
    request = urllib.request.Request(url, headers={'User-Agent': 'game-asset-fetch/1.0'})
    return urllib.request.urlopen(request, timeout=120).read()


def fetch(item):
    name, asset = item
    files, sizes = json.loads(get('https://api.polyhaven.com/files/' + asset)), []
    for label, (kind, size) in MAPS.items():
        entry = files[kind][size]['jpg']
        data = get(entry['url'])
        if hashlib.md5(data).hexdigest() != entry['md5']:
            raise ValueError('MD5 mismatch: %s %s' % (name, label))
        with open(os.path.join(OUT, '%s_%s.jpg' % (name, label)), 'wb') as f:
            f.write(data)
        sizes.append(round(len(data) / 1e6, 1))
    return name, asset, sizes


os.makedirs(OUT, exist_ok=True)
failed = 0
with futures.ThreadPoolExecutor(6) as pool:
    jobs = {pool.submit(fetch, item): item for item in SETS.items()}
    for job in futures.as_completed(jobs):
        try:
            print(*job.result(), flush=True)
        except Exception as error:
            failed += 1
            print('FAILED', jobs[job], repr(error), flush=True)
sys.exit(1 if failed else 0)
