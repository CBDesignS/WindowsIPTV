import struct
import sys
import zlib

def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))

def rounded(x, y, left, top, right, bottom, radius):
    dx = max(left + radius - x, 0, x - right + radius)
    dy = max(top + radius - y, 0, y - bottom + radius)
    return dx * dx + dy * dy <= radius * radius

def pixel(x, y):
    if not rounded(x, y, 0.03, 0.03, 0.97, 0.97, 0.21):
        return (0, 0, 0, 0)
    if rounded(x, y, 0.17, 0.23, 0.83, 0.72, 0.08):
        if 0.42 <= x <= 0.62 and abs(y - 0.475) <= (0.62 - x) * 0.57:
            return (255, 255, 255, 255)
        if not rounded(x, y, 0.224, 0.284, 0.776, 0.666, 0.035):
            return (102, 235, 211, 255)
    if rounded(x, y, 0.36, 0.77, 0.64, 0.823, 0.025):
        return (102, 235, 211, 255)
    return (21, 34, 59, 255)

def png(size):
    rows = bytearray()
    for row in range(size):
        rows.append(0)
        for col in range(size):
            samples = [pixel((col + x) / size, (row + y) / size)
                       for x in (0.25, 0.75) for y in (0.25, 0.75)]
            visible = [p for p in samples if p[3]]
            rows.extend([sum(p[c] for p in visible) // max(1, len(visible)) for c in range(3)]
                        + [len(visible) * 255 // 4])
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', size, size, 8, 6, 0, 0, 0))
            + chunk(b'IDAT', zlib.compress(rows, 9)) + chunk(b'IEND', b''))

sizes = (16, 24, 32, 48, 64, 128, 256)
images = [png(size) for size in sizes]
offset = 6 + len(sizes) * 16
entries = []
for size, image in zip(sizes, images):
    entries.append(struct.pack('<BBBBHHII', size % 256, size % 256, 0, 0, 1, 32, len(image), offset))
    offset += len(image)
with open(sys.argv[1], 'wb') as output:
    output.write(struct.pack('<HHH', 0, 1, len(sizes)) + b''.join(entries + images))
