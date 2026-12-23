"""Create an empty Unity project that installs this package and runs its tests."""
from pathlib import Path
import json
import os
import sys

EDITOR = '6000.3.10f1'
package = Path(__file__).resolve().parents[1]
if len(sys.argv) != 2:
    raise SystemExit('Usage: python testproject.py /path/to/new-project')
project = Path(sys.argv[1]).resolve()
if project.is_relative_to(package):
    raise SystemExit('Choose a new directory outside the package.')
(project / 'Packages').mkdir(parents=True, exist_ok=False)
(project / 'Assets').mkdir()
(project / 'ProjectSettings').mkdir()
name = json.loads((package / 'package.json').read_text(encoding='utf-8'))['name']
# Relative, so the project also works inside a container.
location = Path(os.path.relpath(package, project / 'Packages')).as_posix()
(project / 'Packages/manifest.json').write_text(json.dumps({
    'dependencies': {name: 'file:' + location, 'com.unity.test-framework': '1.6.0',
                     'com.unity.modules.physics': '1.0.0', 'com.unity.modules.physics2d': '1.0.0'},
    'testables': [name],
}, indent=2), encoding='utf-8')
(project / 'ProjectSettings/ProjectVersion.txt').write_text(f'm_EditorVersion: {EDITOR}\n', encoding='utf-8')
print(project)
