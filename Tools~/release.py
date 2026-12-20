"""Stage the same source as UPM and legacy Assets archives in a new directory."""
from pathlib import Path
import json
import os
import shutil
import subprocess
import sys
import tarfile

root = Path(__file__).resolve().parents[1]
manifest = json.loads((root / 'package.json').read_text(encoding='utf-8'))
version = manifest['version']
out = Path(sys.argv[1]).resolve()
if out.is_relative_to(root):
    raise SystemExit('Choose a new directory outside the package.')
out.mkdir(parents=True, exist_ok=False)
names = ['package.json','README.md','CHANGELOG.md','LICENSE.md','AI_HANDOFF.md',
         'CONTRIBUTING.md','Runtime','Editor','Tests','Documentation~','Samples~']
with tarfile.open(out / f'com.kinanalesh.audiokit-{version}.tgz','w:gz') as archive:
    for name in names:
        archive.add(root / name, 'package/'+name)
        meta = root / (name+'.meta')
        if meta.is_file():
            archive.add(meta, 'package/'+meta.name)
if '--upm-only' in sys.argv:
    raise SystemExit(0)

lab = out / 'ExportProject'
target = lab / 'Assets' / 'KinanAudioKit'
target.mkdir(parents=True)
for name in ['Runtime','Editor','Samples~','Documentation~']:
    shutil.copytree(root / name, target / name.rstrip('~'))
    if (root/(name+'.meta')).exists():
        shutil.copy2(root/(name+'.meta'),target)
for name in ['README.md','LICENSE.md','CHANGELOG.md','AI_HANDOFF.md','CONTRIBUTING.md']:
    doc = (root/name).read_text(encoding='utf-8')
    (target/name).write_text(doc.replace('Documentation~/','Documentation/').replace('Samples~/','Samples/'), encoding='utf-8')
(lab/'Packages').mkdir()
(lab/'Packages/manifest.json').write_text(json.dumps({'dependencies':manifest['dependencies']}))
(lab/'ProjectSettings').mkdir()
(lab/'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 6000.3.10f1\n')
(lab/'Assets/Editor').mkdir()
(lab/'Assets/Editor/ExportKit.cs').write_text('''
using UnityEditor;
public static class ExportKit {
    public static void Run() {
        AssetDatabase.ExportPackage("Assets/KinanAudioKit","../KinanAudioKit-VERSION.unitypackage",ExportPackageOptions.Recurse);
    }
}
'''.replace('VERSION',version))
args=['unity','run',str(lab),'--no-tail','--timeout','300','--log-file',str(out/'export.log')]
if os.getenv('AUDIOKIT_EDITOR'):
    args+=['--editor-path',os.environ['AUDIOKIT_EDITOR']]
subprocess.run(args+['--','-executeMethod','ExportKit.Run'],check=True)
legacy=out/f'KinanAudioKit-{version}.unitypackage'
with tarfile.open(legacy) as package:
    paths=[package.extractfile(m).read().decode().strip() for m in package if m.name.endswith('/pathname')]
    assert 'Assets/KinanAudioKit/Runtime/Audio.cs' in paths
    assert 'Assets/KinanAudioKit/Editor/AudioStudio.cs' in paths
    assert all(p.startswith('Assets/KinanAudioKit') for p in paths)
print('Legacy asset count',len(paths))
