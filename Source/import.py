"""Blender 4.4 background entry point for ChillBP Launcher."""
from pathlib import Path
import sys,runpy,json,bpy
base=Path(__file__).resolve().parent
dest=Path(sys.argv[sys.argv.index('--')+1])
if bpy.app.version[:2]!=(4,4):
    raise ValueError('Choose Blender 4.4.x (tested on 4.4.3)')
obj=bpy.data.objects.get('Character')
if not obj or obj.type!='MESH' or not bpy.data.objects.get('Character Pose') or not obj.find_armature():
    raise ValueError('Expected BP Character Studio mesh Character and rig Character Pose')
if not obj.data.uv_layers.active:raise ValueError('No UV map')
converted=runpy.run_path(str(base/'convert.py'),run_name='__main__')
report=runpy.run_path(str(base/'validate.py'))['inspect_model'](dest,converted['R'])
if not {'LookPosX','LookNegX','LookUp','LookDown'}<=set(report['shapes']):raise ValueError('Missing eye pivots')
dest.with_suffix('.json').write_text(json.dumps(report),encoding='utf8')
print('CHILLBP_IMPORT_OK',report['sha256'])

