import os, shutil, subprocess, zipfile

base = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\wp_app'
bdir = os.path.join(base, 'build')
classes = os.path.join(bdir, 'classes')
gen_dir = os.path.join(bdir, 'gen')
dex_out = os.path.join(bdir, 'dex_out')
for d in (classes, gen_dir, dex_out):
    if os.path.exists(d):
        shutil.rmtree(d)
    os.makedirs(d, exist_ok=True)

javac = r'C:\Program Files\Eclipse Adoptium\jdk-11.0.32.101-hotspot\bin\javac.exe'
aj = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\platforms\android-29\android.jar')
bt = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\29.0.2')
aapt2 = os.path.join(bt, 'aapt2.exe')
d8 = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\36.0.0\d8.bat')
zipalign = os.path.join(bt, 'zipalign.exe')
apksigner = os.path.join(bt, 'lib', 'apksigner.jar')
ks = os.path.join(bdir, 'elenx.keystore')

# 1) Compile resources and link first so R.java (including R.raw.elenx_wp) is generated before javac
res_zip = os.path.join(bdir, 'res.zip')
if os.path.exists(res_zip):
    os.remove(res_zip)
subprocess.run([aapt2, 'compile', '--dir', os.path.join(base, 'res'), '-o', res_zip], check=True)
unsigned = os.path.join(bdir, 'unsigned.apk')
subprocess.run([
    aapt2, 'link', '-o', unsigned, '-I', aj,
    '--manifest', os.path.join(base, 'AndroidManifest.xml'),
    '-R', res_zip, '--java', gen_dir, '--auto-add-overlay', '-0', 'mp4'
], check=True)

# 2) Compile Java sources + generated R.java -> classes -> classes.dex
java_files = []
for root_dir in (os.path.join(base, 'src'), gen_dir):
    for r, _, fs in os.walk(root_dir):
        for f in fs:
            if f.endswith('.java'):
                java_files.append(os.path.join(r, f))

subprocess.run([javac, '-source', '8', '-target', '8', '-bootclasspath', aj, '-d', classes] + java_files, check=True)
class_files = []
for r, _, fs in os.walk(classes):
    for f in fs:
        if f.endswith('.class'):
            class_files.append(os.path.join(r, f))

subprocess.run(['cmd', '/c', d8, '--lib', aj, '--output', dex_out] + class_files, check=True)

# 3) Inject classes.dex while preserving ZIP_STORED on res/raw/elenx_wp.mp4
withdex = os.path.join(bdir, 'withdex.apk')
with zipfile.ZipFile(unsigned, 'r') as zin, zipfile.ZipFile(withdex, 'w') as zout:
    for i in zin.infolist():
        compress = zipfile.ZIP_STORED if i.filename.endswith('.mp4') else i.compress_type
        zout.writestr(i, zin.read(i.filename), compress_type=compress)
    zout.write(os.path.join(dex_out, 'classes.dex'), 'classes.dex', compress_type=zipfile.ZIP_DEFLATED)

aligned = os.path.join(bdir, 'aligned.apk')
final_apk = os.path.join(bdir, 'ElenxWallpaper.apk')
subprocess.run([zipalign, '-f', '-p', '4', withdex, aligned], check=True)
subprocess.run(['java', '-jar', apksigner, 'sign', '--ks', ks, '--ks-pass', 'pass:elenx123', '--out', final_apk, aligned], check=True)

with zipfile.ZipFile(final_apk, 'r') as zf:
    info = zf.getinfo('res/raw/elenx_wp.mp4')
    assert info.compress_type == zipfile.ZIP_STORED, f'Expected STORED mp4, got {info.compress_type}'
    print('Verified ZIP_STORED res/raw/elenx_wp.mp4:', info.file_size, 'bytes')
print('Built ElenxWallpaper.apk:', os.path.getsize(final_apk), 'bytes')
