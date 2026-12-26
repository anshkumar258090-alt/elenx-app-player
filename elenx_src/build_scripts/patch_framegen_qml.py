import re
import struct
import zlib


def build_framegen_svgs():
    """Return 6 compact 32x32 Elenx FrameGen bolt SVGs for SidebarStream* RCC2 slots."""
    bolt_path = (
        '<path d="M17.8 6L9.5 17.4H15.6L14.2 26L22.5 14.6H16.4L17.8 6Z" fill="{bolt}"/>'
    )
    arc_path = (
        '<path d="M8.4 23.2A10.2 10.2 0 0 1 8.4 8.8M23.6 8.8A10.2 10.2 0 0 1 23.6 23.2" '
        'stroke="{arc}" stroke-width="1.6" stroke-linecap="round"/>'
    )

    def mk(bolt_c, arc_c, bg_c=None):
        bg = f'<rect x="2" y="2" width="28" height="28" rx="7" fill="{bg_c}"/>' if bg_c else ''
        s = (
            '<svg width="32" height="32" viewBox="0 0 32 32" fill="none" '
            'xmlns="http://www.w3.org/2000/svg">'
            + bg
            + arc_path.format(arc=arc_c)
            + bolt_path.format(bolt=bolt_c)
            + '</svg>'
        )
        return s.encode('utf-8')

    return {
        'SidebarStream.svg': mk('#334155', '#64748B'),
        'SidebarStream_hover.svg': mk('#0F172A', '#334155', '#CBD5E1'),
        'SidebarStream_click.svg': mk('#0F172A', '#1E293B', '#94A3B8'),
        'SidebarStreamActive.svg': mk('#10B981', '#059669', '#D1FAE5'),
        'SidebarStreamActive_hover.svg': mk('#059669', '#047857', '#A7F3D0'),
        'SidebarStreamActive_click.svg': mk('#047857', '#065F46', '#6EE7B7'),
    }


def _find_sidebar_stream(hp_buf: bytearray):
    pos = 14488000
    end = 15155000
    while pos < end:
        idx = hp_buf.find(b'\x78', pos, end)
        if idx == -1 or idx < 8:
            break
        if hp_buf[idx + 1] in (0x9c, 0xda, 0x5e, 0x01):
            payload_sz, uncomp_sz = struct.unpack('>II', hp_buf[idx - 8:idx])
            if 20000 < uncomp_sz < 400000 and 500 < payload_sz < 100000:
                try:
                    raw_comp = bytes(hp_buf[idx:idx + payload_sz - 4])
                    dec = zlib.decompress(raw_comp)
                    if len(dec) == uncomp_sz and b'objectName: "sidebar"' in dec:
                        return idx, payload_sz, dec.decode('utf-8', 'ignore')
                except Exception:
                    pass
        pos = idx + 1
    raise RuntimeError('Sidebar QML zlib stream not found in HD-Player.exe')


def _replace_block_starting_at(text: str, marker: str, replacement: str) -> str:
    start = text.find(marker)
    assert start != -1, f'Marker not found: {marker}'
    brace_open = text.find('{', start)
    assert brace_open != -1
    depth = 0
    i = brace_open
    n = len(text)
    while i < n:
        ch = text[i]
        if ch == '{':
            depth += 1
        elif ch == '}':
            depth -= 1
            if depth == 0:
                return text[:start] + replacement + text[i + 1:]
        i += 1
    raise RuntimeError(f'Unclosed block for {marker}')


def _compact_qml_keep_logic(txt: str) -> str:
    txt = re.sub(r'^\ufeff?/\*.*?\*/\s*', '', txt, count=1, flags=re.S)
    txt = txt.replace('\r\n', '\n').replace('\r', '\n')
    out_lines = []
    for ln in txt.split('\n'):
        stripped = ln.strip()
        if not stripped or stripped.startswith('//'):
            continue
        out_lines.append(stripped)
    return '\n'.join(out_lines) + '\n'


def patch_framegen_sidebar_qml(hp_buf: bytearray):
    idx, payload_sz, txt = _find_sidebar_stream(hp_buf)
    if 'pIsFrameGenEnabled' in txt:
        print('  Sidebar already contains FrameGen QML hook; skipping duplicate patch')
        return

    # 1. Add FrameGen state properties right next to pIsEcoModeSoundEnabled
    anchor_prop = 'property bool pIsEcoModeSoundEnabled: false'
    assert anchor_prop in txt
    txt = txt.replace(
        anchor_prop,
        anchor_prop + '\n'
        '    property bool pIsFrameGenEnabled: false\n'
        '    property int pFrameGenFps: 240\n'
        '    property string pFrameGenMode: "max"\n'
        '    property UiWindowedPopup pFrameGenWin: null',
        1,
    )

    # 2. Initialize pFrameGenFps safely in Component.onCompleted
    anchor_init = 'pGameControlsEnabled = uiBackend.confGetInstanceBool("game_controls_enabled")'
    assert anchor_init in txt
    txt = txt.replace(
        anchor_init,
        anchor_init + '\n'
        '        var cfgFps = uiBackend.confGetInstanceI32("max_fps")\n'
        '        if (cfgFps >= 120 && cfgFps <= 400) pFrameGenFps = cfgFps',
        1,
    )

    # 3. Repurpose pLiveStream slot into Elenx FrameGen Boost sidebar button
    old_live = (
        'PlrSidebarElement {\n'
        '            pElementId: pLiveStream'
    )
    marker = 'PlrSidebarElement {'
    pos = txt.find('pElementId: pLiveStream')
    assert pos != -1, 'pElementId: pLiveStream not found'
    elem_start = txt.rfind(marker, 0, pos)
    assert elem_start != -1
    sub_prefix = txt[elem_start:pos + 25]

    new_framegen_elem = '''PlrSidebarElement {
            pElementId: pLiveStream
            pAsset: pIsFrameGenEnabled ? "SidebarStreamActive" : "SidebarStream"
            pTooltipText: qsTranslate("QObject", "FrameGen Boost")
            pIsEnable: true
            pIsFeatureEnable: true
            pAcceptedMouseButtons: Qt.LeftButton | Qt.RightButton
            onMouseReleased: function(mouseButton, mouseModifier) {
                plrBackend.logUIAction("Sidebar", "FrameGen")
                if (mouseButton === Qt.RightButton)
                    fToggleFrameGen(!pIsFrameGenEnabled)
                else
                    fOpenFrameGenPopup()
            }
        }'''
    txt = _replace_block_starting_at(txt, txt[elem_start:pos + len('pElementId: pLiveStream')], new_framegen_elem)

    # 4. Insert iFrameGenPopupComponent right before iEcoModePopupComponent
    eco_comp_anchor = 'id: iEcoModePopupComponent'
    eco_comp_pos = txt.find(eco_comp_anchor)
    assert eco_comp_pos != -1
    comp_start = txt.rfind('Component {', 0, eco_comp_pos)
    assert comp_start != -1

    framegen_popup_qml = '''Component {
        id: iFrameGenPopupComponent
        UiWindowedPopup {
            id: iFrameGenPopup
            contentWidth: 252
            contentHeight: 224
            visible: false

            Rectangle {
                anchors.fill: parent
                color: UiTheme.colors.primary80
                border.width: 1
                border.color: UiTheme.colors.primary60

                ColumnLayout {
                    spacing: 7
                    anchors.fill: parent
                    anchors.margins: 10

                    RowLayout {
                        Layout.fillWidth: true
                        Text {
                            text: qsTranslate("QObject", "Elenx FrameGen")
                            font: UiTheme.fonts.titleExtraSmall
                            color: UiTheme.colors.primary10
                            Layout.fillWidth: true
                        }
                        UiToggleButton {
                            id: iFrameGenToggleBtn
                            checked: pIsFrameGenEnabled
                            pSize: UiTheme.toggleButtons.sizes.small
                            onCheckedChanged: {
                                if (pIsFrameGenEnabled !== checked)
                                    fToggleFrameGen(checked)
                            }
                        }
                    }

                    Text {
                        text: pIsFrameGenEnabled
                            ? ("ACTIVE  •  " + pFrameGenFps + " FPS  •  " + (pFrameGenMode === "max" ? "Max" : (pFrameGenMode === "pacing" ? "Pacing" : "LowLat")))
                            : "STANDBY  •  Real FPS & Latency Boost"
                        font: UiTheme.fonts.bodyExtraSmall
                        color: pIsFrameGenEnabled ? "#059669" : UiTheme.colors.primary20
                        Layout.fillWidth: true
                    }

                    Rectangle { height: 1; color: UiTheme.colors.primary60; Layout.fillWidth: true }

                    Text { text: "Pacing Mode"; font: UiTheme.fonts.bodyExtraSmall; color: UiTheme.colors.primary20 }
                    RowLayout {
                        Layout.fillWidth: true
                        spacing: 4
                        UiButton {
                            Layout.fillWidth: true; text: "Max"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenMode === "max" ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenMode("max")
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "Pacing"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenMode === "pacing" ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenMode("pacing")
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "LowLat"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenMode === "latency" ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenMode("latency")
                        }
                    }

                    Text { text: "Target FPS Cap"; font: UiTheme.fonts.bodyExtraSmall; color: UiTheme.colors.primary20 }
                    RowLayout {
                        Layout.fillWidth: true
                        spacing: 4
                        UiButton {
                            Layout.fillWidth: true; text: "120"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenFps === 120 ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenFps(120)
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "144"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenFps === 144 ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenFps(144)
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "240"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenFps === 240 ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenFps(240)
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "400"; pSize: UiTheme.buttons.sizes.small
                            pColor: pFrameGenFps === 400 ? UiTheme.buttons.colors.accent : UiTheme.buttons.colors.secondary
                            onClicked: fSetFrameGenFps(400)
                        }
                    }

                    RowLayout {
                        Layout.fillWidth: true
                        spacing: 6
                        UiButton {
                            Layout.fillWidth: true; text: "Boost & Trim"; pSize: UiTheme.buttons.sizes.small
                            pColor: UiTheme.buttons.colors.secondary
                            onClicked: {
                                plrBackend.onTrimMemoryClicked()
                                Qt.openUrlExternally("elenx-framegen://trim")
                            }
                        }
                        UiButton {
                            Layout.fillWidth: true; text: "Dashboard"; pSize: UiTheme.buttons.sizes.small
                            pColor: UiTheme.buttons.colors.accent
                            onClicked: {
                                iFrameGenPopup.close()
                                Qt.openUrlExternally("elenx-framegen://open")
                            }
                        }
                    }
                }
            }
        }
    }

    '''
    txt = txt[:comp_start] + framegen_popup_qml + txt[comp_start:]

    # 5. Add helper functions next to fOpenEcoModePopup()
    fn_anchor = 'function fOpenEcoModePopup() {'
    assert fn_anchor in txt
    framegen_fns = '''function fToggleFrameGen(enable) {
        pIsFrameGenEnabled = enable
        if (enable) {
            plrBackend.enableFpsDisplay(true)
            plrBackend.enableVsync(false)
            plrBackend.enableHighFps(true)
            plrBackend.setMaxFps(pFrameGenFps)
            uiBackend.runForceGpu(true)
            uiBackend.confSetInstanceBool("enable_vsync", false)
            uiBackend.confSetInstanceBool("enable_high_fps", true)
            uiBackend.confSetInstanceI32("max_fps", pFrameGenFps)
            uiBackend.confCommit()
            plrBackend.onTrimMemoryClicked()
            fShowToast("FrameGen ON (" + pFrameGenFps + " FPS)")
            Qt.openUrlExternally("elenx-framegen://start/" + pFrameGenFps + "/" + pFrameGenMode + "/1")
        } else {
            fShowToast("FrameGen OFF")
            Qt.openUrlExternally("elenx-framegen://stop")
        }
    }

    function fSetFrameGenFps(fps) {
        pFrameGenFps = fps
        if (pIsFrameGenEnabled) fToggleFrameGen(true)
    }

    function fSetFrameGenMode(mode) {
        pFrameGenMode = mode
        if (pIsFrameGenEnabled) fToggleFrameGen(true)
    }

    function fOpenFrameGenPopup() {
        if (pFrameGenWin != null) {
            if (pFrameGenWin.visible) {
                pFrameGenWin.close()
                return
            }
            pFrameGenWin.destroy()
            pFrameGenWin = null
        }
        pFrameGenWin = iFrameGenPopupComponent.createObject(iAppwin)
        pFrameGenWin.x = iSidebar.mapToGlobal(0, 0).x - pFrameGenWin.width + pFrameGenWin.shadowThickness
        pFrameGenWin.y = fGetPopupTopPoint(pLiveStream) - pFrameGenWin.shadowThickness
        pFrameGenWin.show()
    }

    '''
    txt = txt.replace(fn_anchor, framegen_fns + fn_anchor, 1)

    # 6. Close pFrameGenWin on orientation change
    ori_anchor = 'if (pEcoModeWin != null && pEcoModeWin.visible)'
    assert ori_anchor in txt
    txt = txt.replace(
        ori_anchor,
        'if (pFrameGenWin != null && pFrameGenWin.visible)\n            pFrameGenWin.close()\n        ' + ori_anchor,
        1,
    )

    # 7. Compact whitespace/comments to fit existing compressed QML slot cleanly
    compacted = _compact_qml_keep_logic(txt)
    raw_bytes = compacted.encode('utf-8')
    new_z = zlib.compress(raw_bytes, 9)
    max_z = payload_sz - 4
    assert len(new_z) <= max_z, f'Sidebar QML compressed {len(new_z)} > slot {max_z}'

    # Basic syntax/brace sanity
    assert compacted.count('{') == compacted.count('}'), 'Unbalanced braces in patched Sidebar QML'

    hp_buf[idx - 8:idx] = struct.pack('>II', len(new_z) + 4, len(raw_bytes))
    hp_buf[idx:idx + len(new_z)] = new_z
    if len(new_z) < max_z:
        hp_buf[idx + len(new_z):idx + max_z] = b'\x00' * (max_z - len(new_z))

    print(f'  Patched FrameGen Sidebar QML @ {idx}: raw={len(raw_bytes)} comp={len(new_z)}/{max_z} bytes')
