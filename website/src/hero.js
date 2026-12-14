import * as THREE from 'three';
import { SVGLoader } from 'three/addons/loaders/SVGLoader.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

const FORMATS = [
  'ZUGFeRD', 'Factur-X', 'XRechnung', 'Peppol BIS', 'UBL', 'CII', 'KSeF', 'FatturaPA',
  'CFDI 4.0', 'NF-e', 'ZATCA', 'GST', 'MyInvois', 'VERI*FACTU', 'EDIFACT', 'PDF/A-3',
];

// the logo, flipped to y-up so the extruded shapes keep their winding
const LOGO_SVG = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><g transform="matrix(1 0 0 -1 0 512)">
<path id="body" d="M128 40H320L424 144V440a32 32 0 0 1-32 32H128a32 32 0 0 1-32-32V72a32 32 0 0 1 32-32Z"/>
<path id="fold" d="M320 40V112a32 32 0 0 0 32 32H424Z"/></g></svg>`;

const STROKES = [
  { pts: [[198, 240], [146, 306], [198, 372]], color: 0xffffff },
  { pts: [[322, 240], [374, 306], [322, 372]], color: 0xffffff },
  { pts: [[282, 228], [238, 384]], color: 0xc9bcff },
];

function makeLogo() {
  const group = new THREE.Group();
  const data = new SVGLoader().parse(LOGO_SVG);
  const depth = 46;

  const bodyMat = new THREE.MeshPhysicalMaterial({
    color: 0x512bd4, metalness: 0.15, roughness: 0.28, clearcoat: 1, clearcoatRoughness: 0.15,
    emissive: 0x2a1270, emissiveIntensity: 0.35,
  });
  const foldMat = new THREE.MeshPhysicalMaterial({
    color: 0x9b83f0, metalness: 0.1, roughness: 0.25, clearcoat: 1, emissive: 0x4b35a8, emissiveIntensity: 0.3,
  });

  data.paths.forEach((path) => {
    const isFold = path.userData.node.id === 'fold';
    SVGLoader.createShapes(path).forEach((shape) => {
      const geo = new THREE.ExtrudeGeometry(shape, {
        depth: isFold ? 14 : depth, bevelEnabled: true, bevelThickness: 6, bevelSize: 5, bevelSegments: 6, curveSegments: 24,
      });
      const mesh = new THREE.Mesh(geo, isFold ? foldMat : bodyMat);
      if (isFold) mesh.position.z = depth + 2;
      group.add(mesh);
    });
  });

  // code brackets as rounded tubes on the front face
  STROKES.forEach(({ pts, color }) => {
    const mat = new THREE.MeshPhysicalMaterial({ color, roughness: 0.2, clearcoat: 1, emissive: color, emissiveIntensity: 0.25 });
    const v = pts.map(([x, y]) => new THREE.Vector3(x, 512 - y, depth + 14));
    const path = new THREE.CurvePath();
    for (let i = 0; i < v.length - 1; i++) path.add(new THREE.LineCurve3(v[i], v[i + 1]));
    group.add(new THREE.Mesh(new THREE.TubeGeometry(path, 32 * (v.length - 1), 17, 16, false), mat));
    v.forEach((p) => {
      const s = new THREE.Mesh(new THREE.SphereGeometry(17, 20, 16), mat);
      s.position.copy(p);
      group.add(s);
    });
  });

  // center and scale to world units
  const pivot = new THREE.Group();
  group.position.set(-260, -256, -depth / 2);
  pivot.add(group);
  pivot.scale.setScalar(0.0085);
  return pivot;
}

function chipTexture(text) {
  const dpr = 2;
  const c = document.createElement('canvas');
  const ctx = c.getContext('2d');
  const font = `600 ${30 * dpr}px Inter, "Segoe UI", system-ui, sans-serif`;
  ctx.font = font;
  const w = Math.ceil(ctx.measureText(text).width + 56 * dpr);
  const h = 64 * dpr;
  c.width = w; c.height = h;
  ctx.font = font;
  const r = h / 2;
  ctx.beginPath();
  ctx.roundRect(2, 2, w - 4, h - 4, r);
  ctx.fillStyle = 'rgba(26, 16, 60, 0.88)';
  ctx.fill();
  ctx.lineWidth = 3 * dpr;
  ctx.strokeStyle = 'rgba(155, 131, 240, 0.85)';
  ctx.stroke();
  ctx.fillStyle = '#ece8ff';
  ctx.textBaseline = 'middle';
  ctx.textAlign = 'center';
  ctx.fillText(text, w / 2, h / 2 + 2);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = 4;
  return { tex, aspect: w / h };
}

function dotTexture() {
  const c = document.createElement('canvas');
  c.width = c.height = 64;
  const ctx = c.getContext('2d');
  const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
  g.addColorStop(0, 'rgba(255,255,255,1)');
  g.addColorStop(0.25, 'rgba(220,210,255,0.8)');
  g.addColorStop(1, 'rgba(155,131,240,0)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, 64, 64);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export function initHero(canvas) {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.1;

  const scene = new THREE.Scene();
  const pmrem = new THREE.PMREMGenerator(renderer);
  scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;

  const camera = new THREE.PerspectiveCamera(40, 1, 0.1, 100);
  camera.position.set(0, 0, 11);

  scene.add(new THREE.AmbientLight(0x8a70ff, 0.6));
  const key = new THREE.DirectionalLight(0xffffff, 2.2);
  key.position.set(4, 6, 8);
  scene.add(key);
  const rim = new THREE.PointLight(0x9b83f0, 60, 30);
  rim.position.set(-5, -2, -3);
  scene.add(rim);

  const stage = new THREE.Group(); // positioned per layout
  scene.add(stage);

  const logo = makeLogo();
  const logoHolder = new THREE.Group();
  logoHolder.add(logo);
  stage.add(logoHolder);

  // soft glow behind the document
  const glow = new THREE.Sprite(new THREE.SpriteMaterial({
    map: dotTexture(), color: 0x6b46ff, transparent: true, opacity: 0.55, depthWrite: false, blending: THREE.AdditiveBlending,
  }));
  glow.scale.setScalar(9);
  glow.position.z = -2;
  stage.add(glow);

  // ring of format chips orbiting the document
  const ring = new THREE.Group();
  ring.rotation.set(0.35, 0, -0.18);
  stage.add(ring);
  const R = 2.9;
  const chips = FORMATS.map((name, i) => {
    const { tex, aspect } = chipTexture(name);
    const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, transparent: true, depthWrite: false }));
    const h = 0.36;
    sprite.scale.set(h * aspect, h, 1);
    sprite.userData = { angle: (i / FORMATS.length) * Math.PI * 2, base: new THREE.Vector2(h * aspect, h), y: Math.sin(i * 2.3) * 0.35 };
    ring.add(sprite);
    return sprite;
  });

  // packets flying from the document to the chips: "one model, every format"
  const PACKETS = FORMATS.length;
  const packetGeo = new THREE.BufferGeometry();
  const packetPos = new Float32Array(PACKETS * 3);
  packetGeo.setAttribute('position', new THREE.BufferAttribute(packetPos, 3));
  const packets = new THREE.Points(packetGeo, new THREE.PointsMaterial({
    map: dotTexture(), size: 0.28, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, color: 0xd9ceff,
  }));
  ring.add(packets);
  const packetPhase = Array.from({ length: PACKETS }, () => Math.random());

  // star dust
  const STARS = 1400;
  const starGeo = new THREE.BufferGeometry();
  const sp = new Float32Array(STARS * 3);
  const seeds = new Float32Array(STARS);
  for (let i = 0; i < STARS; i++) {
    const r = 4 + Math.random() * 16;
    const th = Math.random() * Math.PI * 2;
    const ph = Math.acos(2 * Math.random() - 1);
    sp[i * 3] = r * Math.sin(ph) * Math.cos(th);
    sp[i * 3 + 1] = r * Math.sin(ph) * Math.sin(th) * 0.6;
    sp[i * 3 + 2] = r * Math.cos(ph) - 6;
    seeds[i] = Math.random();
  }
  starGeo.setAttribute('position', new THREE.BufferAttribute(sp, 3));
  const stars = new THREE.Points(starGeo, new THREE.PointsMaterial({
    map: dotTexture(), size: 0.09, transparent: true, depthWrite: false, opacity: 0.8,
    blending: THREE.AdditiveBlending, color: 0xb8a8ff, sizeAttenuation: true,
  }));
  scene.add(stars);

  // interaction state
  const pointer = new THREE.Vector2();
  const target = new THREE.Vector2();
  addEventListener('pointermove', (e) => {
    target.set((e.clientX / innerWidth) * 2 - 1, -(e.clientY / innerHeight) * 2 + 1);
  });

  let wide = true;
  function resize() {
    const w = canvas.clientWidth, h = canvas.clientHeight;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    wide = camera.aspect > 1.15;
    camera.position.z = wide ? 11 : 13.5;
    camera.updateProjectionMatrix();
    // put the scene right of the copy on wide screens, above it on narrow ones
    const halfW = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2)) * camera.position.z * camera.aspect;
    stage.position.set(wide ? Math.min(halfW * 0.42, 4.2) : 0, wide ? 0 : 2.6, 0);
    stage.scale.setScalar(wide ? 0.9 : 0.75);
  }
  new ResizeObserver(resize).observe(canvas);
  resize();

  let visible = true;
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; }).observe(canvas);

  const clock = new THREE.Clock();
  const tmp = new THREE.Vector3();
  function frame() {
    requestAnimationFrame(frame);
    if (!visible) { clock.getDelta(); return; }
    clock.getDelta();
    const t = clock.elapsedTime * (reduced ? 0.15 : 1);
    const scroll = Math.min(scrollY / innerHeight, 1.2);

    pointer.lerp(target, 0.05);

    // the document floats, follows the pointer and turns away when scrolling
    logoHolder.rotation.y = Math.sin(t * 0.5) * 0.35 + pointer.x * 0.5 + scroll * 1.6;
    logoHolder.rotation.x = Math.cos(t * 0.4) * 0.08 - pointer.y * 0.3;
    logoHolder.position.y = Math.sin(t * 0.9) * 0.15;
    stage.rotation.x = scroll * 0.4;

    ring.rotation.z = -0.18 + pointer.x * 0.08;
    ring.rotation.x = 0.35 - pointer.y * 0.1;

    chips.forEach((s, i) => {
      const a = s.userData.angle + t * 0.18;
      s.position.set(Math.cos(a) * R, s.userData.y + Math.sin(t + i) * 0.06, Math.sin(a) * R);
      // chips at the back fade and shrink
      const front = (Math.sin(a) + 1) / 2;
      s.material.opacity = 0.25 + front * 0.75;
      const k = 0.75 + front * 0.25;
      s.scale.set(s.userData.base.x * k, s.userData.base.y * k, 1);
      s.renderOrder = Math.round(front * 100);

      const p = (packetPhase[i] + t * 0.35) % 1;
      const e = p * p * (3 - 2 * p);
      tmp.copy(s.position).multiplyScalar(e);
      tmp.y += Math.sin(p * Math.PI) * 0.6;
      packetPos.set([tmp.x, tmp.y, tmp.z], i * 3);
    });
    packetGeo.attributes.position.needsUpdate = true;
    packets.material.opacity = 0.9;

    stars.rotation.y = t * 0.015 + pointer.x * 0.05;
    stars.rotation.x = pointer.y * 0.03;
    glow.material.opacity = 0.45 + Math.sin(t * 1.3) * 0.1;

    renderer.render(scene, camera);
  }
  frame();
}
