"""3DS HOME Menu banner (.bnr) and icon (SMDH) without bannertool.

The banner is a fixed CGFX model (a flat quad showing one 256x128 RGBA4444 texture) plus a jingle, in a
CBMD container. The template (made once with bannertool from a 256x128 image + the CLOWNSEC jingle) is
stored decompressed; a banner is the template with its texture swapped, LZ11-compressed, then wrapped.
"""
import struct

TEX_OFF, TEX_W, TEX_H = 0x1580, 256, 128           # in the template's CGFX: RGBA4444, 8x8 Z-order tiles


def _morton(x, y):
    m = 0
    for b in range(3):
        m |= ((x >> b) & 1) << (2 * b) | ((y >> b) & 1) << (2 * b + 1)
    return m


def _tiled(rgba, w, h, enc, bpp):
    """row-major RGBA bytes -> the GPU's 8x8 Z-order tiles (tiles left to right, top row first)"""
    out = bytearray(w * h * bpp)
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            v = enc(rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3])
            o = (((y >> 3) * (w >> 3) + (x >> 3)) * 64 + _morton(x & 7, y & 7)) * bpp
            out[o:o + bpp] = v.to_bytes(bpp, 'little')
    return bytes(out)


def _rgba4(r, g, b, a):
    return (r >> 4) << 12 | (g >> 4) << 8 | (b >> 4) << 4 | (a >> 4)


def _rgb565(r, g, b, a):
    return (r >> 3) << 11 | (g >> 2) << 5 | (b >> 3)


def lz11(data):
    """LZ11 'compression' with literals only: valid for every reader, 1/8 larger than the input"""
    n = len(data)
    out = bytearray([0x11, n & 0xFF, (n >> 8) & 0xFF, (n >> 16) & 0xFF] if n < 1 << 24
                    else [0x11, 0, 0, 0] + list(n.to_bytes(4, 'little')))
    for i in range(0, n, 8):
        out.append(0)
        out += data[i:i + 8]
    while len(out) % 4:
        out.append(0)
    return bytes(out)


def make_banner(cgfx_template, bcwav, rgba256x128):
    assert len(rgba256x128) == TEX_W * TEX_H * 4
    tex = _tiled(rgba256x128, TEX_W, TEX_H, _rgba4, 2)
    cg = bytearray(cgfx_template)
    cg[TEX_OFF:TEX_OFF + len(tex)] = tex
    return _cbmd(bytes(cg), bcwav)


def _cbmd(cg, bcwav):
    body = lz11(cg)
    hdr = bytearray(0x88)
    hdr[0:4] = b'CBMD'
    struct.pack_into('<I', hdr, 0x08, 0x88)                  # CGFX 0 (common)
    cw = (0x88 + len(body) + 0x1F) & ~0x1F
    struct.pack_into('<I', hdr, 0x84, cw)                    # the jingle
    out = bytes(hdr) + body
    return out + bytes(cw - len(out)) + bcwav


# ---- the "film frame" banner: the video-player look VidInjector's CIAs have (a film border around a
# 200x120 picture with rounded corners). The model is VidInjector's own, taken at run time from the
# VidInjector9002-CLI.exe Studio already downloads (it isn't shipped with Studio). In it the picture
# is texture 0 (RGB565, 256x128, the picture in its top-left 200x120). Textures 1 and 2 (a rounded-
# corner mask, ETC1, and the 64x32 film strip) VidInjector writes the same on every build: they are
# film_mask.bin, taken from its output.
FILM_CGFX_SIZE = 96896
FILM_TEX_OFF, FILM_MASK_OFF, FILM_MASK_LEN = 0x3280, 0x13280, 0x4800   # mask + the film strip
FILM_W, FILM_H = 200, 120


def film_template_from_vidinjector(exe_bytes, mask):
    """the film-frame model out of VidInjector's exe (None if this VidInjector doesn't have it)"""
    assert len(mask) == FILM_MASK_LEN
    i = -1
    while True:
        i = exe_bytes.find(b'CGFX\xff\xfe', i + 1)
        if i < 0:
            return None
        if struct.unpack_from('<I', exe_bytes, i + 0x0C)[0] == FILM_CGFX_SIZE:
            cg = bytearray(exe_bytes[i:i + FILM_CGFX_SIZE])
            if len(cg) == FILM_CGFX_SIZE and cg[0x1F60:0x1F64] == b'TXOB':   # (texture 0's header)
                cg[FILM_MASK_OFF:FILM_MASK_OFF + FILM_MASK_LEN] = mask
                return bytes(cg)


def make_banner_film(film_template, bcwav, rgba200x120):
    """film-frame banner from a 200x120 RGBA picture"""
    assert len(rgba200x120) == FILM_W * FILM_H * 4
    full = bytearray(TEX_W * TEX_H * 4)                      # (outside the 200x120 isn't shown)
    for y in range(FILM_H):
        full[y * TEX_W * 4:(y * TEX_W + FILM_W) * 4] = rgba200x120[y * FILM_W * 4:(y + 1) * FILM_W * 4]
    tex = _tiled(bytes(full), TEX_W, TEX_H, _rgb565, 2)
    cg = bytearray(film_template)
    cg[FILM_TEX_OFF:FILM_TEX_OFF + len(tex)] = tex
    return _cbmd(bytes(cg), bcwav)


def _utf16(s, n):
    b = (s or '').encode('utf-16-le')[:n - 2]
    return b + bytes(n - len(b))


def make_smdh(short, long_, publisher, rgba48):
    """SMDH: the same names in all 16 languages, 'visible' flags, a 24x24 and a 48x48 RGB565 icon"""
    assert len(rgba48) == 48 * 48 * 4
    s = bytearray(0x36C0)
    s[0:4] = b'SMDH'
    for lang in range(16):
        o = 0x8 + lang * 0x200
        s[o:o + 0x80] = _utf16(short, 0x80)
        s[o + 0x80:o + 0x180] = _utf16(long_, 0x100)
        s[o + 0x180:o + 0x200] = _utf16(publisher, 0x80)
    # the same settings devkitPro's smdhtool writes for the CLOWNSEC Player itself
    s[0x2008:0x2018] = bytes.fromhex('a0a000a0a000a0a0a0a0a00000000000')   # age ratings: no restriction
    struct.pack_into('<I', s, 0x2018, 0xFFFFFFFF)            # region: all
    struct.pack_into('<I', s, 0x2028, 0x141)                 # visible on HOME, allow 3D, record usage
    small = bytearray(24 * 24 * 4)                           # 2x2 box filter of the 48x48
    for y in range(24):
        for x in range(24):
            for c in range(4):
                v = sum(rgba48[((2 * y + dy) * 48 + 2 * x + dx) * 4 + c] for dy in (0, 1) for dx in (0, 1))
                small[(y * 24 + x) * 4 + c] = v // 4
    s[0x2040:0x2040 + 0x480] = _tiled(bytes(small), 24, 24, _rgb565, 2)
    s[0x24C0:0x24C0 + 0x1200] = _tiled(rgba48, 48, 48, _rgb565, 2)
    return bytes(s)
