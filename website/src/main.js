import './style.css';
import { initHero } from './hero.js';
import { initGlobe } from './globe.js';

function webglAvailable() {
  try {
    const c = document.createElement('canvas');
    return !!(window.WebGLRenderingContext && (c.getContext('webgl2') || c.getContext('webgl')));
  } catch { return false; }
}

// ---------- 3D scenes ----------
if (webglAvailable()) {
  initHero(document.getElementById('hero-canvas'));

  const card = document.getElementById('country-card');
  const flag = document.getElementById('cc-flag');
  const name = document.getElementById('cc-name');
  const format = document.getElementById('cc-format');
  initGlobe(document.getElementById('globe-canvas'), ([code, country, , , formats]) => {
    flag.textContent = code;
    name.textContent = country;
    format.textContent = formats;
    card.classList.remove('flash');
    void card.offsetWidth; // restart the animation
    card.classList.add('flash');
  });
} else {
  document.querySelector('.globe-wrap').style.display = 'none';
}

// ---------- nav ----------
const nav = document.querySelector('.nav');
addEventListener('scroll', () => nav.classList.toggle('scrolled', scrollY > 20), { passive: true });

// ---------- scroll reveal + counters ----------
function countUp(el) {
  const to = Number(el.dataset.count);
  const start = performance.now();
  const step = (now) => {
    const p = Math.min((now - start) / 1400, 1);
    el.textContent = Math.round(to * (1 - Math.pow(1 - p, 3)));
    if (p < 1) requestAnimationFrame(step);
  };
  requestAnimationFrame(step);
}

const io = new IntersectionObserver((entries) => {
  entries.forEach((e) => {
    if (!e.isIntersecting) return;
    e.target.classList.add('visible');
    e.target.querySelectorAll('[data-count]').forEach(countUp);
    io.unobserve(e.target);
  });
}, { threshold: 0.15 });
document.querySelectorAll('.reveal').forEach((el, i) => {
  el.style.transitionDelay = `${(i % 3) * 80}ms`;
  io.observe(el);
});

// ---------- 3D tilt on cards ----------
if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
  document.querySelectorAll('.tilt').forEach((el) => {
    el.addEventListener('pointermove', (e) => {
      const r = el.getBoundingClientRect();
      const x = (e.clientX - r.left) / r.width, y = (e.clientY - r.top) / r.height;
      el.style.setProperty('--mx', `${x * 100}%`);
      el.style.setProperty('--my', `${y * 100}%`);
      el.style.transform = `perspective(900px) rotateX(${(0.5 - y) * 8}deg) rotateY(${(x - 0.5) * 10}deg) translateY(-4px)`;
    });
    el.addEventListener('pointerleave', () => { el.style.transform = ''; });
  });
}

// ---------- copy install command ----------
const copyBtn = document.getElementById('copy-install');
copyBtn.addEventListener('click', async () => {
  const hint = copyBtn.querySelector('.copy-hint');
  try {
    await navigator.clipboard.writeText('dotnet add package OpenEInvoice');
    hint.textContent = 'copied ✓';
  } catch { hint.textContent = 'select & copy'; }
  setTimeout(() => { hint.textContent = 'copy'; }, 1800);
});
