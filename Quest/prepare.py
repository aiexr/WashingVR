"""Pack the shared palette shader into the native player and stage original songs."""
from pathlib import Path
from shutil import copyfile

root = Path(__file__).resolve().parent
game = root.parent / 'Assets/WashingVR'
assets = root / 'build/assets'
assets.mkdir(exist_ok=True, parents=True)
with (root / 'build/Shaders.hpp').open('w') as output:
    for suffix, name in [('vert', 'vertexSource'), ('frag', 'fragmentSource')]:
        source = (root / ('Shaders/scene.' + suffix)).read_text()
        source = source.replace('#include "Surfaces.hlsl"', (game / 'Rendering/Surfaces.hlsl').read_text())
        output.write(f'constexpr char {name}[] = R"shader({source})shader";\n')
copyfile(root / 'readings.tsv.gz', assets / 'readings.tsv.gz')
for title in ('Drift', 'Pulse', 'Redline'):
    for suffix in ('.wav', 'Chart.txt'):
        copyfile(game / 'Resources/WashingVR' / (title + suffix), assets / (title + suffix))
