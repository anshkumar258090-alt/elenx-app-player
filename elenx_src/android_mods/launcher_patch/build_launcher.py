import hashlib
import os
import struct
import subprocess
import zipfile
import zlib

base = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\launcher_inspect'
# Always patch cleanly from BaseElenxLauncher.apk / base_classes.dex
src_apk = os.path.join(base, 'BaseElenxLauncher.apk')
dex_path = os.path.join(base, 'base_classes.dex')
patched_dex = os.path.join(base, 'classes_patched2.dex')
unsigned_apk = os.path.join(base, 'ElenxLauncher_unsigned2.apk')
aligned_apk = os.path.join(base, 'ElenxLauncher_aligned2.apk')
final_apk = os.path.join(base, 'ElenxLauncher.apk')

data = bytearray(open(dex_path, 'rb').read())

def patch_at(off, expected_hex, new_hex):
    exp = bytes.fromhex(expected_hex)
    new = bytes.fromhex(new_hex)
    assert len(exp) == len(new)
    cur = bytes(data[off:off+len(exp)])
    assert cur == exp, f'Mismatch at 0x{off:x}: got {cur.hex()} expected {exp.hex()}'
    data[off:off+len(exp)] = new

# 1. Search for games & apps bar (0x7f0a028b): nop if-eqz at 00cf (2c363a) so searchBar.setVisibility(8) runs unconditionally alongside dock
patch_at(0x2c363a, '38031000', '00000000')
# 2. HomeActivity.s1() -> return-void (stop cloud layout fetch from re-injecting Store)
patch_at(0x2c33cc, '55200a23', '0e000000')
# 3. z5.f.onCreate -> unconditionally skip App Center / Store (-189064234) insertion at 0083 (56741a)
patch_at(0x56741a, '38001500', '28150000')
# 4. z5.f.q() -> use Cursor.getInt for page/desktop/state, direct const=1 checks, and exclude ANY row whose data column contains "com.bluestacks.gamecenter"
patch_at(
    0x566ecc,
    '72208f0420000c05711051c605000a05'
    '72208f0430000c06711051c606000a06'
    '72208f0440000c07711051c607000a07'
    '7210d1c901000a0834850b0022083b227010dec808007220c1c9810028f2'
    '6208576d6e1027c608000a0833861700'
    '62065b6d6e1027c606000a0633670f00'
    '7220c8c951000c051f055322702012f909000c067220c1c96500',
    '72208c0420000a0572208c0430000a0672208c0440000a07'
    '7210d1c901000a0834850b0022083b227010dec808007220c1c9810028f2'
    '12183386280033872600'
    '125672208f0460000c0638060a001a08916c6e20d8c686000a0639061700'
    '7220c8c951000c051f055322702012f909000c067220c1c96500'
    '00000000000000000000000000000000'
)
# 5. z5.d.s() -> replace duplicate "com.android.launcher3" with "com.bluestacks.gamecenter" in default hiddenappslist & never remove it even if cloud overrides hiddenappslist
patch_at(0x5667d2, '1a0b836c', '1a0b916c')
patch_at(0x5668ae, '39010500', '28050000')
# 6. HomeActivity.E0(DefaultHomeLayout) -> drop dead debug log block, run loop, then remove("com.bluestacks.gamecenter") before return
e0_orig = (
    '1a0081197110eb5400000c002201a72170100ec701001a02d76e6e2019c721006e10afc605000c026e2019c721006e1028c701000c0112022322b52d6e30e1541002'
    '22003b227010dec800006e10de5d05000c056e10ef5d05000c057210ccc905000c057210a4c905000a01380144007210a5c905000c011f01a70e6e10e55d01000c021a0319696e20dcc632000a0238020a006e10e35d01000c0172203fc9100028e16e10e55d01000c021a0359726e20dcc632000a023802d6ff6e10e45d01000c017210ccc901000c017210a4c901000a023802c8ff7210a5c901000c021f02a80e6e10ea5d02000c0272203fc9200028ed1100'
)
e0_loop = (
    '22003b227010dec800006e10de5d05000c056e10ef5d05000c057210ccc905000c057210a4c905000a01380144007210a5c905000c011f01a70e6e10e55d01000c021a0319696e20dcc632000a0238020a006e10e35d01000c0172203fc9100028e16e10e55d01000c021a0359726e20dcc632000a023802d6ff6e10e45d01000c017210ccc901000c017210a4c901000a023802c8ff7210a5c901000c021f02a80e6e10ea5d02000c0272203fc9200028ed'
)
e0_new = e0_loop + '1a01916c6e20efc810001100' + ('0000' * 28)
patch_at(0x2c0e64, e0_orig, e0_new)
# 7. Desktop.d(Item, int) -> block any Item with packageName == "com.bluestacks.gamecenter" (return true early, keeping v2=1, v1=0 for 002a)
patch_at(
    0x2c90d4,
    '54b059236e104c0d0a000c016e106d0301000c0171201bb210000a001201121239001a0054b05c2362034d233230060062034f23333010001a0be0127110eb540b000c0b1a0c94832310b52d6e30e154cb000f02',
    '54b059231a01916c6e20dbc601000a011212380103000f026e104c0d0a000c016e106d0301000c0171201bb210000a0012013900110054b05c2362034d233230060062034f23333007000f020000000000000000'
)
# 8. z5.f.onCreate -> force System Apps at (0, 0) branch (0044: nop if-eqz at 0x56739c) since Store at (0, 0) is removed
patch_at(0x56739c, '38000d00', '00000000')

# Recompute SHA-1 signature (bytes 32..end) & Adler32 checksum (bytes 12..end)
data[12:32] = hashlib.sha1(data[32:]).digest()
data[8:12] = struct.pack('<I', zlib.adler32(data[12:]) & 0xffffffff)
open(patched_dex, 'wb').write(data)

with zipfile.ZipFile(src_apk, 'r') as zin, zipfile.ZipFile(unsigned_apk, 'w') as zout:
    for info in zin.infolist():
        if info.filename.startswith('META-INF/'):
            continue
        payload = bytes(data) if info.filename == 'classes.dex' else zin.read(info.filename)
        zi = zipfile.ZipInfo(info.filename, date_time=(2024, 1, 1, 0, 0, 0))
        zi.compress_type = zipfile.ZIP_STORED if (info.compress_type == zipfile.ZIP_STORED or info.filename == 'resources.arsc') else zipfile.ZIP_DEFLATED
        zout.writestr(zi, payload, compress_type=zi.compress_type)

bt = r'C:\Users\MAXXXX\AppData\Local\Android\Sdk\build-tools\36.0.0'
zipalign = os.path.join(bt, 'zipalign.exe')
apksigner = os.path.join(bt, 'lib', 'apksigner.jar')
ks = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\wp_app\build\elenx.keystore'
dexdump = os.path.join(bt, 'dexdump.exe')

subprocess.run([zipalign, '-f', '-p', '4', unsigned_apk, aligned_apk], check=True)
subprocess.run(['java', '-jar', apksigner, 'sign', '--v1-signing-enabled', 'true', '--v2-signing-enabled', 'true',
                '--ks', ks, '--ks-pass', 'pass:elenx123', '--out', final_apk, aligned_apk], check=True)
ver = subprocess.check_output(['java', '-jar', apksigner, 'verify', '-v', final_apk], text=True, stderr=subprocess.STDOUT)
print('ElenxLauncher.apk size:', os.path.getsize(final_apk))
print(ver)

out = subprocess.check_output([dexdump, '-d', patched_dex], text=True, errors='replace')
lines = out.splitlines()
for line in lines:
    if any(k in line for k in ['2c360c:', '2c3634:', '2c363a:', '2c364c:', '2c33cc:', '56741a:', '5667d2:', '5668ae:']):
        print(line)
for k_tag in ('|[566e70]', '|[2c0e54]', '|[2c90c4]'):
    idx = next(i for i, l in enumerate(lines) if k_tag in l)
    print(f'=== verified {k_tag} ===')
    for l in lines[idx:idx+48]:
        if '|[' in l and l != lines[idx]:
            break
        print(l)
