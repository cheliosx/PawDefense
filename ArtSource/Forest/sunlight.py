"""blender -b --factory-startup --python-exit-code 1 --python sunlight.py
Linear data, not display colors. Sample at (unityWorld.xz + (12,8)) / (24,32).
"""
from pathlib import Path
from math import cos, sin, sqrt, tau
import struct
import zlib
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
W, H, PPM = 768, 1024, 32
LIGHT = Vector((-1, .85, .45)).normalized()


def import_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(HERE / 'meadow.fbx'), use_anim=False)
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    m = obj.data
    pos = np.array([obj.matrix_world @ v.co for v in m.vertices])
    # Export was FBX -Z forward / Y up: FBX = (Bx,Bz,-By). Unity's
    # default handedness conversion mirrors FBX X, not the road's depth.
    pos = pos[:, [0, 2, 1]] * (-1, 1, -1)
    tris = np.array([t.vertices[:] for t in m.loop_triangles])
    # meadow.py emits two terrain strips, then isolated soil decals, then
    # solid props. Verify the imported layout rather than guessing by color.
    end = 2 * 166 * 16
    grid = pos[:end].reshape(2, 166, 16, 3)
    assert np.allclose(grid[:, :, :, 2], np.linspace(-9, 24, 166)[None, :, None], atol=1e-4)
    assert np.allclose(grid[:, 0, -1, 0], [13, -13])
    terrain = tris[tris.max(1) < end]
    assert len(terrain) == 2 * 165 * 15 * 2
    others = tris[tris.min(1) >= end]
    # Flat soil grains and footprints at 2-6 mm never cast or occlude.
    props = others[pos[others, 1].max(axis=1) > .01]
    assert len(props) and np.all(pos[end:props.min(), 1] < .01)
    print('Unity XYZ extent', pos.min(0), pos.max(0), 'terrain/props triangles',
          len(terrain), len(props), 'ignored', len(tris) - len(terrain) - len(props), flush=True)
    def bvh(faces):
        return BVHTree.FromPolygons(pos.tolist(), faces.tolist(), all_triangles=True)
    return bvh(terrain), bvh(props)


def receivers(ground):
    # PNG row 0 is z=24 minus half a texel. Shoot from the actual uneven
    # terrain so roadside rocks and roots stay in contact on slopes.
    down = (0., -1., 0.)
    cast = ground.ray_cast
    xs = [(i + .5) / PPM - 12 for i in range(W)]
    pts = []
    for j in range(H):
        z = 24 - (j + .5) / PPM
        for x in xs:
            hit = cast((x, 10., z), down)[0]
            assert hit is not None, (x, z)
            pts.append((x, hit.y + .009, z))
    return pts


def blur(v, passes):
    for _ in range(passes):
        for axis in (0, 1):
            a = np.pad(v, ((1, 1), (0, 0)) if not axis else ((0, 0), (1, 1)), mode='edge')
            if not axis:
                v = .25 * (a[:-2] + 2 * a[1:-1] + a[2:])
            else:
                v = .25 * (a[:, :-2] + 2 * a[:, 1:-1] + a[:, 2:])
    return v


def visibility(pts, props):
    # Interleave stratified rays across neighboring texels. The sun is a
    # disk, so treetops produce wider penumbrae than posts and low stones.
    tangent = LIGHT.cross(Vector((0, 1, 0))).normalized()
    bitangent = LIGHT.cross(tangent)
    cast = props.ray_cast
    sun, ao = np.empty((2, H, W), np.float32)
    for y in range(2):
        for x in range(2):
            phase = 2 * y + x
            disk, sky = [], []
            for k in range(5):
                a = tau * (k / 5 + phase * .25)
                r = .059 * sqrt((k + .5) / 5)
                disk.append((LIGHT + r * (cos(a) * tangent + sin(a) * bitangent)).normalized())
            for k in range(7):
                # Cosine-weighted upper hemisphere, distance-limited to 1.2 m.
                a = tau * (k * .381966 + phase * .25)
                t = (k + .5) / 7
                sky.append((sqrt(t) * cos(a), sqrt(1 - t), sqrt(t) * sin(a)))
            rows = [p for j in range(y, H, 2) for p in pts[j*W+x:(j+1)*W:2]]
            sun[y::2, x::2] = np.fromiter(
                (sum(cast(p, d, 18.)[2] is None for d in disk) / len(disk) for p in rows),
                np.float32, len(rows)).reshape(H//2, W//2)
            def local(p):
                occ = 0.
                for d in sky:
                    dist = cast(p, d, 1.2)[3]
                    if dist is not None:
                        occ += (1. - dist / 1.2)**2
                return 1. - occ / len(sky)
            ao[y::2, x::2] = np.fromiter(map(local, rows), np.float32, len(rows)).reshape(H//2, W//2)
            print('ray pass', phase + 1, '/ 4', flush=True)
    return blur(sun, 2), blur(ao, 4)


def soil():
    rng = np.random.default_rng(7638)
    def coords(n, period):
        t = (np.arange(n) + .5) / period
        f = t % 1
        return t.astype(int), f*f*(3-2*f)
    noise = np.zeros((H, W))
    for size, weight in [(64, .36), (27, .31), (11, .24), (5, .20), (2, .15)]:
        ix, u = coords(W, size)
        iy, v = coords(H, size)
        knots = rng.normal(size=(iy[-1]+2, ix[-1]+2))
        strip = knots[:, ix]*(1-u) + knots[:, ix+1]*u
        noise += weight * (strip[iy]*(1-v[:, None]) + strip[iy+1]*v[:, None])
    return .5 + .16 * np.tanh(.78 * (noise - noise.mean()))


def save(sun, ao, noise):
    pixels = np.rint(np.clip(np.stack([sun, ao, noise], -1), 0, 1)*255).astype('u1')
    # Verify open lane, stump on Unity -X, and exact linear channel levels.
    def probe(x, z):
        return pixels[int((24-z)*PPM), int((x+12)*PPM)]
    print('open, stump, gate, mean:', probe(2, 9), probe(-4.825, 5.73),
          probe(2.36, 17.5), pixels.mean((0, 1)))
    assert tuple(probe(2, 9)[:2]) == (255, 255)
    assert probe(-4.825, 5.73)[0] < 32 and probe(-4.825, 5.73)[1] < 200
    assert abs(pixels[:, :, 2].mean() - 127.5) < 1
    # Raw PNG serialization bypasses Blender color management and gamma.
    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    header = struct.pack('>IIBBBBB', W, H, 8, 2, 0, 0, 0)
    raw = b''.join(b'\0' + row.tobytes() for row in pixels)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header) + chunk(b'IDAT', zlib.compress(raw)) + chunk(b'IEND', b'')
    (HERE / 'canopy.png').write_bytes(png)


if __name__ == '__main__':
    ground, props = import_scene()
    save(*visibility(receivers(ground), props), soil())
