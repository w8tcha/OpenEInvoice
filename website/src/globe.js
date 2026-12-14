import * as THREE from 'three';

// [code, name, lat, lon, formats]
export const COUNTRIES = [
  ['DE', 'Germany', 52.5, 13.4, 'ZUGFeRD · XRechnung'],
  ['FR', 'France', 48.9, 2.35, 'Factur-X'],
  ['IT', 'Italy', 41.9, 12.5, 'FatturaPA'],
  ['ES', 'Spain', 40.4, -3.7, 'Facturae · VERI*FACTU · TicketBAI'],
  ['PT', 'Portugal', 38.7, -9.1, 'CIUS-PT'],
  ['PL', 'Poland', 52.2, 21.0, 'KSeF FA(3)'],
  ['CZ', 'Czechia', 50.1, 14.4, 'ISDOC'],
  ['AT', 'Austria', 48.2, 16.4, 'ebInterface'],
  ['FI', 'Finland', 60.2, 24.9, 'Finvoice'],
  ['DK', 'Denmark', 55.7, 12.6, 'OIOUBL'],
  ['GR', 'Greece', 38.0, 23.7, 'myDATA'],
  ['HU', 'Hungary', 47.5, 19.0, 'NAV Online Számla'],
  ['SI', 'Slovenia', 46.05, 14.5, 'eSLOG'],
  ['NL', 'Netherlands', 52.4, 4.9, 'NLCIUS'],
  ['RO', 'Romania', 44.4, 26.1, 'CIUS-RO'],
  ['RS', 'Serbia', 44.8, 20.5, 'SRBDT'],
  ['HR', 'Croatia', 45.8, 16.0, 'HR-CIUS'],
  ['BE', 'Belgium', 50.85, 4.35, 'Peppol BIS Billing 3.0'],
  ['NO', 'Norway', 59.9, 10.75, 'Peppol BIS Billing 3.0'],
  ['SE', 'Sweden', 59.3, 18.1, 'Peppol BIS Billing 3.0'],
  ['UA', 'Ukraine', 50.45, 30.5, 'Tax invoice of Ukraine'],
  ['RU', 'Russia', 55.75, 37.6, 'UPD'],
  ['TR', 'Türkiye', 39.9, 32.9, 'UBL-TR'],
  ['MX', 'Mexico', 19.4, -99.1, 'CFDI 4.0 · payment complement'],
  ['BR', 'Brazil', -15.8, -47.9, 'NF-e · NFC-e · NFS-e'],
  ['CO', 'Colombia', 4.7, -74.1, 'DIAN'],
  ['PE', 'Peru', -12.05, -77.05, 'SUNAT'],
  ['CL', 'Chile', -33.45, -70.67, 'SII DTE'],
  ['EC', 'Ecuador', -0.18, -78.47, 'SRI'],
  ['CR', 'Costa Rica', 9.93, -84.08, 'Hacienda'],
  ['UY', 'Uruguay', -34.9, -56.2, 'CFE'],
  ['GT', 'Guatemala', 14.63, -90.5, 'FEL'],
  ['DO', 'Dominican Republic', 18.5, -69.9, 'e-CF'],
  ['PY', 'Paraguay', -25.3, -57.6, 'SIFEN'],
  ['PA', 'Panama', 8.98, -79.52, 'FE Panamá'],
  ['BO', 'Bolivia', -16.5, -68.15, 'SIAT'],
  ['SV', 'El Salvador', 13.7, -89.2, 'DTE'],
  ['US', 'United States', 38.9, -77.04, 'DBNAlliance'],
  ['SA', 'Saudi Arabia', 24.7, 46.7, 'ZATCA'],
  ['IN', 'India', 28.6, 77.2, 'GST e-invoice'],
  ['EG', 'Egypt', 30.04, 31.24, 'ETA'],
  ['MY', 'Malaysia', 3.14, 101.7, 'MyInvois · Peppol PINT MY'],
  ['JO', 'Jordan', 31.95, 35.9, 'JoFotara'],
  ['TW', 'Taiwan', 25.03, 121.56, 'Taiwan MIG'],
  ['KZ', 'Kazakhstan', 51.17, 71.45, 'ESF'],
  ['TH', 'Thailand', 13.75, 100.5, 'e-Tax'],
  ['TN', 'Tunisia', 36.8, 10.18, 'TEIF'],
  ['KH', 'Cambodia', 11.55, 104.9, 'CamInvoice'],
  ['PK', 'Pakistan', 33.7, 73.05, 'FBR Digital Invoicing'],
  ['AU', 'Australia', -35.3, 149.1, 'Peppol PINT A-NZ'],
  ['NZ', 'New Zealand', -41.3, 174.8, 'Peppol PINT A-NZ'],
  ['JP', 'Japan', 35.7, 139.7, 'Peppol PINT JP'],
  ['SG', 'Singapore', 1.35, 103.8, 'Peppol PINT SG'],
  ['AE', 'United Arab Emirates', 24.45, 54.4, 'Peppol PINT AE'],
  ['OM', 'Oman', 23.6, 58.4, 'Peppol PINT OM'],
];

// very coarse continent outlines [lon, lat] – just enough for a recognisable dot globe
const LAND = [
  [[-168, 66], [-162, 70], [-140, 70], [-120, 72], [-95, 72], [-80, 73], [-62, 66], [-55, 52], [-66, 45], [-70, 42], [-76, 35], [-81, 31], [-80, 25], [-82, 28], [-84, 30], [-90, 29], [-97, 27], [-97, 22], [-95, 18], [-88, 21], [-87, 15], [-83, 10], [-79, 9], [-77, 8], [-80, 7], [-85, 10], [-92, 14], [-105, 20], [-110, 24], [-112, 30], [-117, 33], [-124, 40], [-125, 48], [-133, 56], [-150, 60], [-165, 60]],
  [[-50, 60], [-42, 60], [-20, 70], [-18, 80], [-40, 83], [-65, 80], [-55, 70]],
  [[-80, 8], [-72, 12], [-60, 10], [-50, 0], [-35, -5], [-39, -15], [-48, -26], [-58, -38], [-65, -42], [-68, -55], [-74, -50], [-73, -38], [-71, -30], [-70, -18], [-76, -14], [-81, -5], [-80, 0]],
  [[-10, 36], [-9, 43], [-2, 44], [-5, 48], [2, 51], [8, 54], [8, 57], [5, 62], [14, 68], [25, 71], [40, 68], [45, 60], [60, 60], [60, 45], [50, 45], [40, 42], [28, 41], [26, 38], [22, 37], [20, 40], [14, 41], [16, 38], [12, 44], [8, 44], [3, 43], [-5, 36]],
  [[-6, 50], [2, 51], [0, 54], [-3, 58], [-6, 57], [-5, 54]],
  [[-17, 15], [-17, 21], [-10, 30], [-6, 36], [10, 37], [20, 32], [32, 31], [35, 28], [43, 12], [51, 12], [40, -2], [40, -15], [35, -25], [20, -35], [17, -30], [12, -17], [13, -6], [9, 4], [-8, 4], [-14, 10]],
  [[44, -25], [50, -15], [49, -12], [44, -18]],
  [[26, 38], [36, 36], [35, 30], [43, 12], [52, 15], [58, 22], [56, 26], [62, 25], [67, 24], [72, 20], [77, 8], [80, 13], [80, 16], [87, 21], [92, 22], [98, 16], [100, 13], [103, 1], [105, 10], [109, 12], [108, 21], [117, 24], [121, 31], [122, 40], [126, 38], [129, 35], [130, 43], [140, 48], [142, 55], [135, 55], [160, 60], [180, 66], [180, 71], [140, 72], [110, 76], [80, 73], [68, 70], [60, 68], [60, 45], [50, 45], [45, 40], [40, 42], [28, 41]],
  [[130, 31], [136, 34], [140, 36], [142, 40], [141, 45], [139, 40], [133, 34]],
  [[95, 5], [105, -6], [115, -8], [125, -9], [140, -8], [141, -3], [130, -1], [118, 1], [117, 7], [109, 2], [100, 2]],
  [[114, -22], [122, -18], [130, -12], [137, -12], [142, -11], [146, -19], [153, -26], [150, -37], [141, -38], [135, -35], [130, -32], [115, -35], [113, -26]],
  [[172, -34], [178, -38], [174, -41], [168, -46], [166, -45], [172, -40]],
  [[120, 22], [122, 25], [121, 23]],
  [[80, 6], [82, 7], [80, 9]],
  [[120, 18], [126, 7], [122, 7]],
];

function inPoly(lon, lat, poly) {
  let inside = false;
  for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) {
    const [xi, yi] = poly[i], [xj, yj] = poly[j];
    if ((yi > lat) !== (yj > lat) && lon < ((xj - xi) * (lat - yi)) / (yj - yi) + xi) inside = !inside;
  }
  return inside;
}

function toVec(lat, lon, r) {
  const phi = THREE.MathUtils.degToRad(90 - lat);
  const theta = THREE.MathUtils.degToRad(lon + 180);
  return new THREE.Vector3(-r * Math.sin(phi) * Math.cos(theta), r * Math.cos(phi), r * Math.sin(phi) * Math.sin(theta));
}

export function initGlobe(canvas, onArc) {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 100);
  camera.position.set(0, 0, 10.8);

  const R = 2.5;
  const globe = new THREE.Group();
  globe.rotation.x = 0.35;
  scene.add(globe);

  // dark ocean body
  globe.add(new THREE.Mesh(
    new THREE.SphereGeometry(R * 0.995, 64, 64),
    new THREE.MeshBasicMaterial({ color: 0x120a2e }),
  ));

  // atmosphere: a halo sprite; the opaque ocean hides its inner part
  const haloTex = (() => {
    const c = document.createElement('canvas');
    c.width = c.height = 512;
    const ctx = c.getContext('2d');
    const g = ctx.createRadialGradient(256, 256, 0, 256, 256, 256);
    g.addColorStop(0.66, 'rgba(110, 80, 255, 0)');
    g.addColorStop(0.715, 'rgba(150, 120, 255, 0.75)');
    g.addColorStop(0.8, 'rgba(110, 80, 255, 0.22)');
    g.addColorStop(1, 'rgba(90, 60, 230, 0)');
    ctx.fillStyle = g; ctx.fillRect(0, 0, 512, 512);
    const t = new THREE.CanvasTexture(c);
    t.colorSpace = THREE.SRGBColorSpace;
    return t;
  })();
  const halo = new THREE.Sprite(new THREE.SpriteMaterial({ map: haloTex, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
  halo.scale.setScalar((R * 2 * 10.8) / Math.sqrt(10.8 ** 2 - R ** 2) / 0.715); // silhouette of the sphere seen from the camera
  scene.add(halo);

  // land as a field of dots (fibonacci sphere filtered by the outlines)
  const N = 16000;
  const land = [];
  const golden = Math.PI * (3 - Math.sqrt(5));
  for (let i = 0; i < N; i++) {
    const y = 1 - (i / (N - 1)) * 2;
    const lat = THREE.MathUtils.radToDeg(Math.asin(y));
    let lon = THREE.MathUtils.radToDeg((i * golden) % (Math.PI * 2)) - 180;
    if (LAND.some((p) => inPoly(lon, lat, p))) land.push(toVec(lat, lon, R));
  }
  const landGeo = new THREE.BufferGeometry().setFromPoints(land);
  globe.add(new THREE.Points(landGeo, new THREE.PointsMaterial({ color: 0x9b83f0, size: 0.045, transparent: true, opacity: 0.9 })));

  // country markers
  const markerTex = (() => {
    const c = document.createElement('canvas');
    c.width = c.height = 64;
    const ctx = c.getContext('2d');
    const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
    g.addColorStop(0, '#fff'); g.addColorStop(0.3, 'rgba(201,188,255,.9)'); g.addColorStop(1, 'rgba(155,131,240,0)');
    ctx.fillStyle = g; ctx.fillRect(0, 0, 64, 64);
    return new THREE.CanvasTexture(c);
  })();
  const markers = COUNTRIES.map(([, , lat, lon]) => {
    const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: markerTex, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
    s.position.copy(toVec(lat, lon, R * 1.01));
    s.scale.setScalar(0.16);
    globe.add(s);
    return s;
  });

  // animated arcs from Germany (where it all started) to every other country
  const origin = toVec(COUNTRIES[0][2], COUNTRIES[0][3], R);
  const SEG = 64;
  const arcs = [];
  function launch(idx) {
    const [, , lat, lon] = COUNTRIES[idx];
    const end = toVec(lat, lon, R);
    const mid = origin.clone().add(end).multiplyScalar(0.5);
    const dist = origin.distanceTo(end);
    mid.setLength(R + dist * 0.45);
    const curve = new THREE.QuadraticBezierCurve3(origin, mid, end);
    const geo = new THREE.BufferGeometry().setFromPoints(curve.getPoints(SEG));
    const mat = new THREE.LineBasicMaterial({ color: 0xc9bcff, transparent: true, opacity: 1, blending: THREE.AdditiveBlending });
    const line = new THREE.Line(geo, mat);
    geo.setDrawRange(0, 0);
    globe.add(line);
    const head = new THREE.Sprite(new THREE.SpriteMaterial({ map: markerTex, color: 0xffffff, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
    head.scale.setScalar(0.22);
    globe.add(head);
    arcs.push({ line, head, curve, born: performance.now(), idx });
    onArc?.(COUNTRIES[idx]);
  }

  // drag to rotate, with inertia
  let dragging = false, lastX = 0, lastY = 0, vel = 0.0018, velX = 0;
  canvas.addEventListener('pointerdown', (e) => { dragging = true; lastX = e.clientX; lastY = e.clientY; canvas.setPointerCapture(e.pointerId); });
  canvas.addEventListener('pointerup', () => { dragging = false; });
  canvas.addEventListener('pointermove', (e) => {
    if (!dragging) return;
    vel = (e.clientX - lastX) * 0.005;
    velX = (e.clientY - lastY) * 0.003;
    globe.rotation.y += vel;
    globe.rotation.x = THREE.MathUtils.clamp(globe.rotation.x + velX, -0.8, 0.9);
    lastX = e.clientX; lastY = e.clientY;
  });

  function resize() {
    const w = canvas.clientWidth, h = canvas.clientHeight;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
  }
  new ResizeObserver(resize).observe(canvas);
  resize();

  let visible = false;
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; }).observe(canvas);

  // start facing Europe
  globe.rotation.y = -THREE.MathUtils.degToRad(13.4 + 90);

  let order = COUNTRIES.map((_, i) => i).slice(1).sort(() => Math.random() - 0.5);
  let next = 0, lastLaunch = 0;
  const LIFE = 2600;

  function frame(now) {
    requestAnimationFrame(frame);
    if (!visible) return;

    if (!dragging) {
      vel += ((reduced ? 0.0004 : 0.0018) - vel) * 0.03;
      globe.rotation.y += vel;
    }

    if (now - lastLaunch > (reduced ? 3000 : 1100)) {
      lastLaunch = now;
      launch(order[next++ % order.length]);
    }

    for (let i = arcs.length - 1; i >= 0; i--) {
      const a = arcs[i];
      const p = (now - a.born) / LIFE;
      if (p >= 1) {
        globe.remove(a.line, a.head); a.line.geometry.dispose(); a.line.material.dispose(); a.head.material.dispose();
        arcs.splice(i, 1);
        continue;
      }
      // grow, hold, then retract from the start
      const grow = Math.min(p / 0.45, 1);
      const shrink = Math.max((p - 0.65) / 0.35, 0);
      const start = Math.floor(shrink * SEG), end = Math.ceil(grow * SEG) + 1;
      a.line.geometry.setDrawRange(start, Math.max(end - start, 0));
      a.head.visible = grow < 1;
      if (a.head.visible) a.head.position.copy(a.curve.getPoint(grow));
      if (p > 0.4 && p < 0.7) {
        const m = markers[a.idx];
        m.scale.setScalar(0.16 + Math.sin(((p - 0.4) / 0.3) * Math.PI) * 0.22);
      }
    }

    const t = now / 1000;
    markers[0].scale.setScalar(0.22 + Math.sin(t * 3) * 0.04);

    renderer.render(scene, camera);
  }
  requestAnimationFrame(frame);
}
