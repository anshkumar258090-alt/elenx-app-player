import os, shutil, subprocess, zipfile

base = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\wp_app'
bdir = os.path.join(base, 'build')
classes = os.path.join(bdir, 'classes')
if os.path.exists(classes):
    shutil.rmtree(classes)
os.makedirs(classes, exist_ok=True)

javac = r'C:\Program Files\Eclipse Adoptium\jdk-11.0.32.101-hotspot\bin\javac.exe'
aj = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\platforms\android-29\android.jar')
bt = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\29.0.2')
aapt2 = os.path.join(bt, 'aapt2.exe')
d8 = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\36.0.0\d8.bat')
zipalign = os.path.join(bt, 'zipalign.exe')
apksigner = os.path.join(bt, 'lib', 'apksigner.jar')
ks = os.path.join(bdir, 'elenx.keystore')

java_files = []
for r, ds, fs in os.walk(os.path.join(base, 'src')):
    for f in fs:
        if f.endswith('.java'):
            java_files.append(os.path.join(r, f))

subprocess.run([javac, '-source', '8', '-target', '8', '-bootclasspath', aj, '-d', classes] + java_files, check=True)
class_files = []
for r, ds, fs in os.walk(classes):
    for f in fs:
        if f.endswith('.class'):
            class_files.append(os.path.join(r, f))

dex_out = os.path.join(bdir, 'dex_out')
os.makedirs(dex_out, exist_ok=True)
subprocess.run(['cmd', '/c', d8, '--lib', aj, '--output', dex_out] + class_files, check=True)

res_zip = os.path.join(bdir, 'res.zip')
subprocess.run([aapt2, 'compile', '--dir', os.path.join(base, 'res'), '-o', res_zip], check=True)
unsigned = os.path.join(bdir, 'unsigned.apk')
subprocess.run([aapt2, 'link', '-o', unsigned, '-I', aj, '--manifest', os.path.join(base, 'AndroidManifest.xml'), '-R', res_zip, '--auto-add-overlay'], check=True)

withdex = os.path.join(bdir, 'withdex.apk')
with zipfile.ZipFile(unsigned, 'r') as zin, zipfile.ZipFile(withdex, 'w') as zout:
    for i in zin.infolist():
        zout.writestr(i, zin.read(i.filename), compress_type=i.compress_type)
    zout.write(os.path.join(dex_out, 'classes.dex'), 'classes.dex', compress_type=zipfile.ZIP_DEFLATED)

aligned = os.path.join(bdir, 'aligned.apk')
final_apk = os.path.join(bdir, 'ElenxWallpaper.apk')
subprocess.run([zipalign, '-f', '-p', '4', withdex, aligned], check=True)
subprocess.run(['java', '-jar', apksigner, 'sign', '--ks', ks, '--ks-pass', 'pass:elenx123', '--out', final_apk, aligned], check=True)
print('Built ElenxWallpaper.apk:', os.path.getsize(final_apk))
