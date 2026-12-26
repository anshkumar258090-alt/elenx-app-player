import os
import re
import struct
import zlib
import shutil
import ctypes

BASE = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build'
ASSETS = os.path.join(BASE, 'elenx_assets')
OUT_BINS = os.path.join(BASE, 'staged_bins')
os.makedirs(OUT_BINS, exist_ok=True)

def build_white_grey_theme(orig_qml: str) -> str:
    replacements = [
        ('property color primary100: "#080A1F"', 'property color primary100: "#AEB6C2"'),
        ('property color primary90: "#1B1E38"',  'property color primary90: "#BAC1CC"'),
        ('property color primary80: "#232642"',  'property color primary80: "#C4CBD5"'),
        ('property color primary70: "#2B2E4C"',  'property color primary70: "#CDD3DC"'),
        ('property color primary60: "#373A58"',  'property color primary60: "#B0B8C4"'),
        ('property color primary50: "#434664"',  'property color primary50: "#9BA5B4"'),
        ('property color primary40: "#565977"',  'property color primary40: "#6F7C8E"'),
        ('property color primary30: "#7F82A0"',  'property color primary30: "#475569"'),
        ('property color primary20: "#B6B8CD"',  'property color primary20: "#263142"'),
        ('property color primary10: "#F7FAFF"',  'property color primary10: "#0F172A"'),

        ('property color subWindowHeader: primary60',      'property color subWindowHeader: primary60'),
        ('property color subWindowHeaderClick: primary10', 'property color subWindowHeaderClick: "#374151"'),
        ('property color subWindowBg: primary70',          'property color subWindowBg: primary70'),
        ('property color seperator: primary70',            'property color seperator: primary60'),

        ('property color accentNormal: "#1A90FF"',           'property color accentNormal: "#475569"'),
        ('property color accentHover: "#2EA4FF"',            'property color accentHover: "#334155"'),
        ('property color accentClick: "#057CEB"',            'property color accentClick: "#1E293B"'),
        ('property color accentClickTransparent: "#4D057CEB"', 'property color accentClickTransparent: "#4D334155"'),

        ('property color secondaryNormal: "#F7FAFF"', 'property color secondaryNormal: "#BCC3CE"'),
        ('property color secondaryHover: "#FFFFFF"',  'property color secondaryHover: "#ABB4C1"'),
        ('property color secondaryClick: "#EDF0F5"',  'property color secondaryClick: "#98A2B2"'),

        ('property color overlayPrimary: "#D9080A1F"', 'property color overlayPrimary: "#EBC4CBD5"'),
        ('property color overLayBlack: "#CC000000"',   'property color overLayBlack: "#99000000"'),
        ('property color overLayGray: "#99000000"',    'property color overLayGray: "#260F172A"'),
        ('property color overLayBright: "#99FFFFFF"',  'property color overLayBright: "#80CDD3DC"'),
        ('property color overLayTint: "#33FFFFFF"',    'property color overLayTint: "#330F172A"'),
    ]
    out = orig_qml
    for a, b in replacements:
        assert a in out, f'Missing in UiThemeObject: {a}'
        out = out.replace(a, b)

    # Fix button text colors & tertiary backgrounds across all states (normal/hover/click) via balanced braces
    def replace_qt_block(src: str, prop_name: str, transform):
        marker = f'property QtObject {prop_name}: QtObject {{'
        pos = src.find(marker)
        if pos == -1:
            return src
        brace_start = src.find('{', pos)
        depth = 0
        end = brace_start
        while end < len(src):
            if src[end] == '{':
                depth += 1
            elif src[end] == '}':
                depth -= 1
                if depth == 0:
                    end += 1
                    break
            end += 1
        return src[:pos] + transform(src[pos:end]) + src[end:]

    for blk in ('accent', 'cloudButton', 'danger', 'accentWhiteBorder', 'alternate'):
        out = replace_qt_block(out, blk, lambda s: s.replace('colors.primary10', '"#FFFFFF"'))
    out = replace_qt_block(out, 'secondary', lambda s: s.replace('colors.primary70', '"#0F172A"'))
    out = replace_qt_block(out, 'tertiary', lambda s: s.replace('"#1AFFFFFF"', '"#140F172A"').replace('"#26FFFFFF"', '"#220F172A"').replace('"#14FFFFFF"', '"#2E0F172A"'))
    out = replace_qt_block(out, 'sliders', lambda s: s.replace('handleBorder: colors.primary80', 'handleBorder: "#D8DDE4"'))
    # Strip header copyright comment to ensure zlib compresses even smaller than original
    out = re.sub(r'^/\*.*?\*/\s*', '', out, flags=re.S)
    return out

def recolor_svg(svg_bytes: bytes) -> bytes:
    s = svg_bytes.decode('utf-8', 'ignore')
    is_danger_bg = any(c in s.upper() for c in ('#FF6952', '#D7412A', '#EB553E', '#FF402F'))
    cmap = {
        '#373A58': '#B0B8C4',
        '#1B1E38': '#BAC1CC',
        '#232642': '#C4CBD5',
        '#080A1F': '#AEB6C2',
        '#2B2E4C': '#CDD3DC',
        '#434664': '#9BA5B4',
        '#B6B8CD': '#334155',
        '#B6B8CC': '#334155',
        '#7F82A0': '#475569',
        '#1A90FF': '#334155',
        '#1990FF': '#334155',
        '#2EA4FF': '#1E293B',
        '#008BEF': '#334155',
        '#F7FAFF': '#FFFFFF' if is_danger_bg else '#0F172A',
    }
    def repl(m):
        c = m.group(0).upper()
        return cmap.get(c, m.group(0))
    res = re.sub(r'#[0-9A-Fa-f]{6}\b', repl, s).encode('utf-8')
    assert len(res) == len(svg_bytes), f'SVG len mismatch {len(res)} != {len(svg_bytes)}'
    return res

def patch_rcc_asset_in_place(buf: bytearray, data_off_abs: int, flags: int, new_bytes: bytes):
    orig_sz = struct.unpack('>I', buf[data_off_abs:data_off_abs+4])[0]
    if flags == 0:
        assert len(new_bytes) <= orig_sz, f'Uncompressed asset too large: {len(new_bytes)} > {orig_sz}'
        buf[data_off_abs:data_off_abs+4] = struct.pack('>I', len(new_bytes))
        buf[data_off_abs+4:data_off_abs+4+len(new_bytes)] = new_bytes
        if len(new_bytes) < orig_sz:
            buf[data_off_abs+4+len(new_bytes):data_off_abs+4+orig_sz] = b'\x00' * (orig_sz - len(new_bytes))
    elif flags == 1:
        comp = zlib.compress(new_bytes, 9)
        new_payload = struct.pack('>I', len(new_bytes)) + comp
        assert len(new_payload) <= orig_sz, f'Compressed asset too large: {len(new_payload)} > {orig_sz}'
        buf[data_off_abs:data_off_abs+4] = struct.pack('>I', len(new_payload))
        buf[data_off_abs+4:data_off_abs+4+len(new_payload)] = new_payload
        if len(new_payload) < orig_sz:
            buf[data_off_abs+4+len(new_payload):data_off_abs+4+orig_sz] = b'\x00' * (orig_sz - len(new_payload))

def patch_qrc_assets_table(buf: bytearray, name_base: int, struct_base: int, data_base: int, total_entries: int, custom_replacements: dict):
    def get_name(off):
        l = struct.unpack('>H', buf[name_base+off:name_base+off+2])[0]
        return buf[name_base+off+6:name_base+off+6+l*2].decode('utf-16be')

    patched_count = 0
    for idx in range(total_entries):
        ent = buf[struct_base+idx*22 : struct_base+(idx+1)*22]
        if len(ent) < 22:
            break
        n_off, flags, _, d_off = struct.unpack('>IHII', ent[:14])
        if flags not in (0, 1):
            continue
        nm = get_name(n_off)
        p = data_base + d_off
        sz = struct.unpack('>I', buf[p:p+4])[0]
        raw = bytes(buf[p+4:p+4+sz])
        if flags == 1:
            raw = zlib.decompress(raw[4:])

        if nm in custom_replacements:
            patch_rcc_asset_in_place(buf, p, flags, custom_replacements[nm])
            patched_count += 1
        elif nm == 'UiThemeObject.qml':
            new_qml = build_white_grey_theme(raw.decode('utf-8'))
            patch_rcc_asset_in_place(buf, p, flags, new_qml.encode('utf-8'))
            patched_count += 1
        elif nm.endswith('.svg'):
            new_svg = recolor_svg(raw)
            if new_svg != raw:
                patch_rcc_asset_in_place(buf, p, flags, new_svg)
                patched_count += 1
        # Bump last_modified timestamp on all RCC entries so Qt6 qmlcache never uses stale .qmlc
        old_ts = struct.unpack('>Q', buf[struct_base+idx*22+14 : struct_base+idx*22+22])[0]
        if old_ts:
            buf[struct_base+idx*22+14 : struct_base+idx*22+22] = struct.pack('>Q', old_ts + 0x10000000)
    print(f'  Patched {patched_count} qrcAssets entries')

def bump_rcc_timestamps(buf: bytearray, struct_base: int, count: int):
    bumped = 0
    for idx in range(count):
        off = struct_base + idx * 22
        flags = struct.unpack('>H', buf[off+4:off+6])[0]
        if flags in (0, 1):
            old_ts = struct.unpack('>Q', buf[off+14:off+22])[0]
            if old_ts:
                buf[off+14:off+22] = struct.pack('>Q', old_ts + 0x10000000)
                bumped += 1
    print(f'  Bumped {bumped} RCC timestamps at 0x{struct_base:x}')

def patch_qml_zlib_streams(buf: bytearray, start: int, end: int, is_mim: bool):
    # Replace dark hardcoded colors & BlueStacks branding in compressed QML streams (stored as [be_payload_sz][be_uncomp_sz][zlib])
    patched = 0
    for m in re.finditer(b'\x78\x9c|\x78\xda', bytes(buf[start:end])):
        zoff = start + m.start()
        if zoff < 8:
            continue
        # Verify Qt RCC format: payload_sz at zoff-8, uncomp_sz at zoff-4
        payload_sz = struct.unpack('>I', buf[zoff-8:zoff-4])[0]
        uncomp_sz = struct.unpack('>I', buf[zoff-4:zoff])[0]
        if not (100 < uncomp_sz < 500000 and 20 < payload_sz < 200000):
            continue
        try:
            raw = zlib.decompress(bytes(buf[zoff:zoff+payload_sz-4]))
        except Exception:
            continue
        if len(raw) != uncomp_sz:
            continue
        txt = raw.decode('utf-8', 'ignore')
        if 'import QtQuick' not in txt:
            continue

        orig_txt = txt
        # Strip header copyright comment to leave headroom if strings grow slightly
        # 1) Hardcoded dark backgrounds -> White-Grey equivalents
        color_subs = [
            ('"#17182A"', '"#C4CBD5"'),
            ('"#272A4A"', '"#B0B8C4"'),
            ('"#4C141524"', '"#4CB0B8C4"'),
            ('"#1C141524"', '"#1CB0B8C4"'),
            ('"#E6080A1F"', '"#F0C4CBD5"'),
            ('"#CC2B2E4C"', '"#CCCAD0DA"'),
            ('"#F22B2E4C"', '"#F2CDD3DC"'),
            ('"#131621"', '"#C4CBD5"'),
            ('"#27324E"', '"#B0B8C4"'),
            ('"#867E96"', '"#475569"'),
            ('"#4DFFFFFF"', '"#4D0F172A"'),
            ('"#33FFFFFF"', '"#330F172A"'),
            ('"#1AFFFFFF"', '"#1A0F172A"'),
            ('"#2EFFFFFF"', '"#2E0F172A"'),
        ]
        for a, b in color_subs:
            txt = txt.replace(a, b)

        # 2) Branding fixes in QML UI
        if 'objectName: "aboutSettings"' in txt:
            txt = txt.replace('visible: uiBackend.oem !== "nxt" ? true : false', 'visible: true')
            txt = txt.replace('visible: uiBackend.oem==="nxt" ? true:false', 'visible: true')
            txt = txt.replace('china-support@bluestacks.com', 'Supportelenx@gmail.com')
            txt = txt.replace('support@bluestacks.com', 'Supportelenx@gmail.com')
            txt = txt.replace('id: iSupportText', 'id: iSupportText\n                            visible: false')
            txt = txt.replace('https://www.bluestacks.cn/faq.html', 'https://elenx.in/')
            txt = txt.replace('http://support.bluestacks.com', 'https://elenx.in/')
            txt = txt.replace('http://www.bluestacks.com', 'https://elenx.in/')
            txt = txt.replace('http://www.bluestacks.cn', 'https://elenx.in/')
            txt = txt.replace('www.bluestacks.com', 'https://elenx.in/')
            txt = txt.replace('www.bluestacks.cn', 'https://elenx.in/')
            txt, cnt_about = re.subn(
                r'(Rectangle\s*\{\s*Layout\.preferredHeight:\s*1\s*color:\s*UiTheme\.colors\.seperator\s*Layout\.fillWidth:\s*true\s*visible:\s*)uiBackend\.oem\s*!==\s*"msi5"(\s*\}\s*UiColumnLayout\s*\{\s*Layout\.fillWidth:\s*true\s*spacing:\s*12\s*visible:\s*)uiBackend\.oem\s*!==\s*"msi5"(\s*Text\s*\{\s*text:\s*qsTranslate\("QObject",\s*"About and other info"\))',
                r'\1false\2false\3',
                txt,
                flags=re.S
            )
            assert cnt_about == 1, f'Expected About and other info block match once, got {cnt_about}'
            txt = txt.replace('©2011 through 2025 now.gg, Inc. All rights reserved worldwide. By using BlueStacks you agree to our ', 'Elenx App Player (P64 Edition) — ')

        txt = txt.replace('title: "BlueStacks Exit Window"', 'title: "Elenx Exit Window"')
        txt = txt.replace('"You can now start BlueStacks."', '"You can now start Elenx."')
        txt = txt.replace('"BlueStacks Login"', '"Elenx Login"')
        txt = txt.replace('"BlueStacks Store"', '"Elenx Store"')
        txt = txt.replace('"Sign in to BlueStacks account to install games and access BlueStacks Store"', '"Sign in to your account to install games and access Store"')
        txt = txt.replace('your current BlueStacks account', 'your current Elenx account')

        # 3) Always keep Elenx White-Grey boot splash instead of online purple space promotion
        if 'id: iBootImage' in txt:
            txt = txt.replace('iBootImage.source =  "file:///" + imagePath;', 'iBootImage.source = "qrcAssets/bootBackgroundImage" + (plrBackend.getOrientation() === 0 ?  "" : "Potrait") + ".jpg"')
            txt = txt.replace('id: iBootLoadingText', 'id: iBootLoadingText\n        opacity: 0')
            txt = txt.replace('visible: uiBackend.confGetBool("bst.enable_boot_banner") || uiBackend.confGetBool("bst.feature.show_boot_banner_preference") === false', 'visible: false')

        # 4) Unlock High-FPS slider up to 400 FPS in PerformanceSettings
        if 'id: iFrameRateSlider' in txt:
            txt = txt.replace('iFrameRateSlider.to = 240', 'iFrameRateSlider.to = 400')

        if txt != orig_txt:
            # Strip copyright header to guarantee compressed payload <= orig payload_sz
            txt_min = re.sub(r'^/\*.*?\*/\s*', '', txt, flags=re.S)
            new_raw = txt_min.encode('utf-8')
            comp = zlib.compress(new_raw, 9)
            if len(comp) + 4 > payload_sz:
                # further compact blank lines/leading spaces safely if needed
                txt_min = '\n'.join(ln.strip() for ln in txt_min.splitlines() if ln.strip())
                new_raw = txt_min.encode('utf-8')
                comp = zlib.compress(new_raw, 9)
            assert len(comp) + 4 <= payload_sz, f'QML at {zoff} compressed too large: {len(comp)+4} > {payload_sz}'
            patch_rcc_asset_in_place(buf, zoff - 8, 1, new_raw)
            patched += 1
    print(f'  Patched {patched} compressed QML streams')

def patch_pe_icons_in_place(buf: bytearray, ico_frames: list):
    # Replace (3, id, 1033) icon frames byte-for-byte in .rsrc without shifting any sections
    e_lfanew = struct.unpack('<I', buf[0x3c:0x40])[0]
    n_sec = struct.unpack('<H', buf[e_lfanew+6:e_lfanew+8])[0]
    opt_sz = struct.unpack('<H', buf[e_lfanew+20:e_lfanew+22])[0]
    sec_off = e_lfanew + 24 + opt_sz
    rsrc_va = rsrc_raw = 0
    for i in range(n_sec):
        s = buf[sec_off+i*40 : sec_off+(i+1)*40]
        if s[:5] == b'.rsrc':
            _, rsrc_va, _, rsrc_raw = struct.unpack('<IIII', s[8:24])
            break
    assert rsrc_raw != 0

    frames_by_id = {idx + 1: data for idx, (_, data) in enumerate(ico_frames)}
    group_bytes = bytearray(struct.pack('<HHH', 0, 1, len(ico_frames)))

    entries = []
    def parse_dir(off, path_ids=()):
        named, id_cnt = struct.unpack('<HH', buf[rsrc_raw+off+12 : rsrc_raw+off+16])
        for i in range(named + id_cnt):
            name_or_id, sub_off = struct.unpack('<II', buf[rsrc_raw+off+16+i*8 : rsrc_raw+off+24+i*8])
            if name_or_id & 0x80000000:
                noff = name_or_id & 0x7fffffff
                nl = struct.unpack('<H', buf[rsrc_raw+noff:rsrc_raw+noff+2])[0]
                label = buf[rsrc_raw+noff+2:rsrc_raw+noff+2+nl*2].decode('utf-16le','ignore')
            else:
                label = name_or_id
            if sub_off & 0x80000000:
                parse_dir(sub_off & 0x7fffffff, path_ids + (label,))
            else:
                entries.append((path_ids + (label,), rsrc_raw + sub_off))

    parse_dir(0)
    for pids, entry_off in entries:
        if len(pids) == 3 and pids[0] == 3 and pids[1] in frames_by_id:
            data_rva, data_sz, _, _ = struct.unpack('<IIII', buf[entry_off:entry_off+16])
            raw_off = rsrc_raw + (data_rva - rsrc_va)
            new_frame = frames_by_id[pids[1]]
            assert len(new_frame) <= data_sz, f'Icon frame {pids[1]} too large: {len(new_frame)} > {data_sz}'
            buf[raw_off:raw_off+len(new_frame)] = new_frame
            if len(new_frame) < data_sz:
                buf[raw_off+len(new_frame):raw_off+data_sz] = b'\x00' * (data_sz - len(new_frame))
            buf[entry_off+4:entry_off+8] = struct.pack('<I', len(new_frame))

    # Also update RT_GROUP_ICON ('APPICON') so byte sizes match new PNG 256 frame
    for idx, (sz, fdata) in enumerate(ico_frames):
        w_b = 0 if sz >= 256 else sz
        group_bytes.extend(struct.pack('<BBBBHHIH', w_b, w_b, 0, 0, 1, 32, len(fdata), idx + 1))

    for pids, entry_off in entries:
        if len(pids) == 3 and pids[0] == 14 and pids[1] == 'APPICON':
            data_rva, data_sz, _, _ = struct.unpack('<IIII', buf[entry_off:entry_off+16])
            raw_off = rsrc_raw + (data_rva - rsrc_va)
            assert len(group_bytes) == data_sz, f'APPICON len mismatch {len(group_bytes)} != {data_sz}'
            buf[raw_off:raw_off+len(group_bytes)] = group_bytes
    print(f'  Replaced {len(ico_frames)} PE icon frames + APPICON group')

def patch_version_info_rsrc(buf: bytearray, subs: list):
    e_lfanew = struct.unpack('<I', buf[0x3c:0x40])[0]
    n_sec = struct.unpack('<H', buf[e_lfanew+6:e_lfanew+8])[0]
    opt_sz = struct.unpack('<H', buf[e_lfanew+20:e_lfanew+22])[0]
    sec_off = e_lfanew + 24 + opt_sz
    rsrc_va = rsrc_raw = 0
    for i in range(n_sec):
        s = buf[sec_off+i*40 : sec_off+(i+1)*40]
        if s[:5] == b'.rsrc':
            _, rsrc_va, _, rsrc_raw = struct.unpack('<IIII', s[8:24])
            break
    assert rsrc_raw != 0
    entries = []
    def parse_dir(off, path_ids=()):
        named, id_cnt = struct.unpack('<HH', buf[rsrc_raw+off+12 : rsrc_raw+off+16])
        for i in range(named + id_cnt):
            name_or_id, sub_off = struct.unpack('<II', buf[rsrc_raw+off+16+i*8 : rsrc_raw+off+24+i*8])
            label = name_or_id
            if name_or_id & 0x80000000:
                noff = name_or_id & 0x7fffffff
                nl = struct.unpack('<H', buf[rsrc_raw+noff:rsrc_raw+noff+2])[0]
                label = buf[rsrc_raw+noff+2:rsrc_raw+noff+2+nl*2].decode('utf-16le','ignore')
            if sub_off & 0x80000000:
                parse_dir(sub_off & 0x7fffffff, path_ids + (label,))
            else:
                entries.append((path_ids + (label,), rsrc_raw + sub_off))
    parse_dir(0)
    total = 0
    for pids, entry_off in entries:
        if len(pids) == 3 and pids[0] == 16:
            data_rva, data_sz, _, _ = struct.unpack('<IIII', buf[entry_off:entry_off+16])
            raw_off = rsrc_raw + (data_rva - rsrc_va)
            slice_b = bytearray(buf[raw_off:raw_off+data_sz])
            for old_str, new_str in subs:
                old_b = old_str.encode('utf-16le')
                new_b = new_str.encode('utf-16le')
                assert len(new_b) <= len(old_b), f'{new_str} longer than {old_str}'
                new_padded = new_b + b'\x00' * (len(old_b) - len(new_b))
                pos = 0
                while True:
                    idx = slice_b.find(old_b, pos)
                    if idx == -1:
                        break
                    slice_b[idx:idx+len(old_b)] = new_padded
                    total += 1
                    pos = idx + len(old_b)
            buf[raw_off:raw_off+data_sz] = slice_b
    return total

def update_pe_checksum_and_strip_sig(buf: bytearray):
    # Strip Authenticode Security Directory (index 4 in DataDirectory) since EXE is modified
    e_lfanew = struct.unpack('<I', buf[0x3c:0x40])[0]
    magic = struct.unpack('<H', buf[e_lfanew+24:e_lfanew+26])[0]
    assert magic == 0x20b # PE32+
    sec_dir_off = e_lfanew + 24 + 112 + 4 * 8
    cert_rva, cert_sz = struct.unpack('<II', buf[sec_dir_off:sec_dir_off+8])
    if cert_rva and cert_sz:
        buf[sec_dir_off:sec_dir_off+8] = b'\x00' * 8
        if cert_rva + cert_sz == len(buf):
            del buf[cert_rva:]
    # Compute new PE CheckSum via imagehlp.CheckSumMappedFile
    imagehlp = ctypes.windll.imagehlp
    hdr_sum = ctypes.c_uint32()
    chk_sum = ctypes.c_uint32()
    raw_arr = (ctypes.c_ubyte * len(buf)).from_buffer(buf)
    res = imagehlp.CheckSumMappedFile(raw_arr, len(buf), ctypes.byref(hdr_sum), ctypes.byref(chk_sum))
    assert res != 0, 'CheckSumMappedFile failed'
    buf[e_lfanew + 24 + 64 : e_lfanew + 24 + 68] = struct.pack('<I', chk_sum.value)
    print(f'  Updated PE CheckSum: 0x{chk_sum.value:08x}, stripped old sig ({cert_sz} bytes)')

# Load generated assets
logo_svg = open(os.path.join(ASSETS, 'BlueStacksLogo.svg'), 'rb').read()
beta_svg = open(os.path.join(ASSETS, 'BlueStacks5Beta.svg'), 'rb').read()
mim_svg  = open(os.path.join(ASSETS, 'BlueStacksMIMTitlebar.svg'), 'rb').read()
boot_land = open(os.path.join(ASSETS, 'bootBackgroundImage.jpg'), 'rb').read()
boot_port = open(os.path.join(ASSETS, 'bootBackgroundImagePotrait.jpg'), 'rb').read()
bg_jpg    = open(os.path.join(ASSETS, 'Background.jpg'), 'rb').read()
cloud_jpg = open(os.path.join(ASSETS, 'CloudSettingsBg.jpg'), 'rb').read()

# Build ICO frames directly from the generated .ico files
def read_ico_frames(ico_path):
    raw = open(ico_path, 'rb').read()
    cnt = struct.unpack('<H', raw[4:6])[0]
    frames = []
    for i in range(cnt):
        w, h, _, _, _, _, sz, off = struct.unpack('<BBBBHHII', raw[6+i*16:22+i*16])
        frames.append((256 if w == 0 else w, raw[off:off+sz]))
    return frames

player_frames = read_ico_frames(os.path.join(ASSETS, 'ProductLogo.ico'))
mim_frames    = read_ico_frames(os.path.join(ASSETS, 'BlueStacksMIM.ico'))

# === 1. Patch HD-Player.exe ===
print('Patching HD-Player.exe...')
hp = bytearray(open(r'C:\Program Files\BlueStacks_nxt\HD-Player.exe', 'rb').read())

# Replace productName "BlueStacks\x00\x00nxt\x00" -> "Elenx\x00\x00\x00\x00\x00\x00\x00nxt\x00"
pn_marker = b'BlueStacks\x00\x00nxt\x00'
pn_idx = hp.find(pn_marker)
assert pn_idx != -1, 'productName marker not found in HD-Player.exe'
hp[pn_idx:pn_idx+10] = b'Elenx\x00\x00\x00\x00\x00'
print(f'  Replaced productName at {pn_idx}')

# Replace PE VersionInfo strings (scoped strictly to .rsrc RT_VERSION)
c1 = patch_version_info_rsrc(hp, [('BlueStacks', 'Elenx'), ('BlueStack Systems', 'Elenx')])
print(f'  Replaced VersionInfo fields: {c1}')

from patch_framegen_qml import build_framegen_svgs, patch_framegen_sidebar_qml

# Replace qrcAssets (RCC2) including Elenx FrameGen Sidebar SVGs
qrc_replacements = {
    'BlueStacksLogo.svg': logo_svg,
    'BlueStacks5Beta.svg': beta_svg,
    'bootBackgroundImage.jpg': boot_land,
    'bootBackgroundImagePotrait.jpg': boot_port,
    'Background.jpg': bg_jpg,
}
qrc_replacements.update(build_framegen_svgs())
patch_qrc_assets_table(
    hp, 21506896, 21536768, 16781840, 677,
    qrc_replacements,
)

# Patch compressed QMLs (RCC1), inject FrameGen Sidebar button + popup, then bump timestamps
patch_qml_zlib_streams(hp, 14488000, 15155000, is_mim=False)
patch_framegen_sidebar_qml(hp)
bump_rcc_timestamps(hp, 15429760, 145)

# Replace PE icons
patch_pe_icons_in_place(hp, player_frames)

# Strip old Authenticode sig + fix PE checksum
update_pe_checksum_and_strip_sig(hp)

open(os.path.join(OUT_BINS, 'HD-Player.exe'), 'wb').write(hp)
print('Saved patched HD-Player.exe:', len(hp))

# === 2. Patch HD-MultiInstanceManager.exe ===
print('Patching HD-MultiInstanceManager.exe...')
mim = bytearray(open(r'C:\Program Files\BlueStacks_nxt\HD-MultiInstanceManager.exe', 'rb').read())

pn_marker_mim = b'BlueStacks\x00\x00nxt\x00'
pn_idx_mim = mim.find(pn_marker_mim)
assert pn_idx_mim != -1, 'productName marker not found in MIM'
mim[pn_idx_mim:pn_idx_mim+10] = b'Elenx\x00\x00\x00\x00\x00'
print(f'  Replaced MIM productName at {pn_idx_mim}')

c_mim = patch_version_info_rsrc(mim, [
    ('BlueStacks Multi Instance Manager', 'Elenx Multi Instance Manager'),
    ('BlueStacks', 'Elenx'),
    ('BlueStack Systems', 'Elenx'),
])
print(f'  Replaced MIM VersionInfo fields: {c_mim}')

patch_qrc_assets_table(
    mim, 3684624, 3690704, 3203328, 147,
    {
        'BlueStacks5Beta.svg': beta_svg,
        'BlueStacksMIMTitlebar.svg': mim_svg,
        'CloudSettingsBg.jpg': cloud_jpg,
    }
)

patch_qml_zlib_streams(mim, 1465000, 1851000, is_mim=True)
bump_rcc_timestamps(mim, 1853296, 61)
patch_pe_icons_in_place(mim, mim_frames)
update_pe_checksum_and_strip_sig(mim)

open(os.path.join(OUT_BINS, 'HD-MultiInstanceManager.exe'), 'wb').write(mim)
print('Saved patched HD-MultiInstanceManager.exe:', len(mim))
