"""Quita la compresion LZ4 interna de WebGL.data: el Brotli del servidor aprieta mucho mas los datos crudos.

Unity comprime data.unity3d con LZ4HC (para leerlo rapido del disco); en la web ese archivo igual se baja entero y
se descomprime en memoria, asi que la capa interna solo agranda la descarga.
"""
import struct


def _lz4(src, size):
    out, i, end = bytearray(), 0, len(src)
    while i < end:
        token = src[i]
        i += 1
        n = token >> 4
        if n == 15:
            while True:
                b = src[i]
                i += 1
                n += b
                if b != 255:
                    break
        out += src[i:i + n]
        i += n
        if i >= end:
            break
        back = src[i] | src[i + 1] << 8
        i += 2
        n = (token & 15) + 4
        if n == 19:
            while True:
                b = src[i]
                i += 1
                n += b
                if b != 255:
                    break
        start = len(out) - back
        if back >= n:
            out += out[start:start + n]
        else:   # la copia se pisa a si misma: se repite el patron
            out += (bytes(out[start:]) * (n // back + 1))[:n]
    assert len(out) == size, 'LZ4 no coincide'
    return bytes(out)


def _unpack(data, mode, size):
    assert mode in (0, 2, 3), 'compresion no soportada: %d' % mode
    return data if mode == 0 else _lz4(data, size)


def bundle(b):
    """Devuelve el mismo UnityFS sin comprimir (o tal cual si ya lo esta)."""
    p = 8
    version = struct.unpack_from('>I', b, p)[0]
    p += 4
    for _ in range(2):
        p = b.index(b'\0', p) + 1
    head = b[:p]
    _, packed, plain, flags = struct.unpack_from('>qIII', b, p)
    p += 20
    if version >= 7:
        p += -p % 16
    assert not flags & 0x80, 'indice al final: formato no soportado'
    info = _unpack(b[p:p + packed], flags & 0x3f, plain)
    p += packed
    if flags & 0x200:
        p += -p % 16
    count = struct.unpack_from('>i', info, 16)[0]
    table, body = bytearray(info[:20]), bytearray()
    for k in range(count):
        plain_size, packed_size, block = struct.unpack_from('>IIH', info, 20 + k * 10)
        body += _unpack(b[p:p + packed_size], block & 0x3f, plain_size)
        p += packed_size
        table += struct.pack('>IIH', plain_size, plain_size, block & ~0x3f)
    table += info[20 + count * 10:]
    flags = flags & ~0x3f
    tail = bytearray(head)
    size_at = len(tail)
    tail += struct.pack('>qIII', 0, len(table), len(table), flags)
    if version >= 7:
        tail += bytes(-len(tail) % 16)
    tail += table
    if flags & 0x200:
        tail += bytes(-len(tail) % 16)
    tail += body
    struct.pack_into('>q', tail, size_at, len(tail))
    return bytes(tail)


def web_data(d):
    """Reescribe WebGL.data con cada paquete UnityFS de adentro sin comprimir."""
    magic = b'UnityWebData1.0\0'
    assert d.startswith(magic), 'no es WebGL.data'
    end = struct.unpack_from('<I', d, len(magic))[0]
    p, files = len(magic) + 4, []
    while p < end:
        offset, size, length = struct.unpack_from('<III', d, p)
        p += 12
        name = d[p:p + length]
        p += length
        content = d[offset:offset + size]
        files.append((name, bundle(content) if content.startswith(b'UnityFS\0') else content))
    offset = end
    head = bytearray(magic + struct.pack('<I', end))
    for name, content in files:
        head += struct.pack('<III', offset, len(content), len(name)) + name
        offset += len(content)
    return bytes(head) + b''.join(content for _, content in files)
