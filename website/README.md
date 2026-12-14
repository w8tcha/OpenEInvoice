# OpenEInvoice website

Landing page for OpenEInvoice, built with [Vite](https://vite.dev) and [three.js](https://threejs.org).

```
npm install
npm run dev       # http://localhost:5173
npm run build     # static site in dist/
npm run preview   # serve dist/
```

- `index.html` – page content
- `src/hero.js` – hero scene: the extruded logo with format chips orbiting it
- `src/globe.js` – dot globe with the supported countries and animated arcs (country list in `COUNTRIES`)
- `src/main.js` – scroll reveals, counters, card tilt, copy button
- `src/style.css` – styles

The build uses relative paths (`base: './'`), so `dist/` can be served from any folder.
