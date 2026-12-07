// Mapa de agencias (mashup): combina las agencias de EurekaBank (SQL Server en AWS, vía el API REST)
// con el mapa de OpenStreetMap (Leaflet), la ubicación del navegador (Geolocation API) y las rutas de OSRM.
// OSRM recibe las coordenadas como longitud,latitud; Leaflet las usa como latitud,longitud.
(function () {
  const datos = document.getElementById('datosAgencias');
  if (!datos || typeof L === 'undefined') {
    const aviso = document.getElementById('avisoMapa');
    if (aviso) aviso.textContent = 'No se pudo cargar el mapa (sin internet).';
    return;
  }
  const agencias = JSON.parse(datos.textContent);
  const esc = t => String(t ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const $ = id => document.getElementById(id);

  const mapa = L.map('mapa').setView([-0.25, -78.47], 11);
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19, attribution: '&copy; colaboradores de OpenStreetMap'
  }).addTo(mapa);

  const iconoBanco = L.divIcon({ className: 'pin-banco', html: '🏦', iconSize: [34, 34], iconAnchor: [17, 30] });
  const iconoYo = L.divIcon({ className: 'pin-yo', html: '🧍', iconSize: [30, 30], iconAnchor: [15, 28] });

  let origen = null, marcadorYo = null, destino = null, capasRuta = [], rutas = [];
  let tiempos = null; // codigo -> { duration (s), distance (m) } de la OSRM Table API; null = sin comparar

  const marcadores = agencias.map(a => {
    const m = L.marker([a.latitud, a.longitud], { icon: iconoBanco, title: a.nombre }).addTo(mapa);
    m.bindPopup(`<b>${esc(a.nombre)}</b><br>${esc(a.direccion)}`);
    m.on('click', () => elegir(a));
    return m;
  });
  if (marcadores.length) mapa.fitBounds(L.featureGroup(marcadores).getBounds().pad(0.15));

  // ---------- Distancia en línea recta (fórmula de Haversine), solo para ordenar la lista ----------
  function km(a, b) {
    const r = 6371, rad = x => x * Math.PI / 180;
    const dLat = rad(b.lat - a.lat), dLon = rad(b.lng - a.lng);
    const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.lat)) * Math.cos(rad(b.lat)) * Math.sin(dLon / 2) ** 2;
    return 2 * r * Math.asin(Math.sqrt(h));
  }

  function pintarLista() {
    const lista = agencias.map(a => ({ a, d: origen ? km(origen, { lat: a.latitud, lng: a.longitud }) : null, t: tiempos && tiempos[a.codigo] }));
    // Con la comparación de OSRM se ordena por tiempo de viaje; si falló, por distancia en línea recta.
    if (tiempos) lista.sort((x, y) => (x.t ? x.t.duration : Infinity) - (y.t ? y.t.duration : Infinity));
    else if (origen) lista.sort((x, y) => x.d - y.d);
    $('listaAgencias').innerHTML = lista.map(({ a, d, t }, i) => `
      <li><button type="button" data-codigo="${esc(a.codigo)}" class="${destino && destino.codigo === a.codigo ? 'activa' : ''}">
        <strong>${esc(a.nombre)}</strong>${origen && i === 0 ? ` <span class="chip-cercana">${tiempos ? 'más conveniente' : 'más cercana'}</span>` : ''}
        <span>${esc(a.ciudad)}${t ? ` · <b class="chip-tiempo">${Math.round(t.duration / 60)} min</b> · ${(t.distance / 1000).toFixed(1)} km en auto`
          : d != null ? ' · ' + d.toFixed(1) + ' km en línea recta' : ''}</span>
      </button></li>`).join('');
    document.querySelectorAll('#listaAgencias button').forEach(b =>
      b.onclick = () => elegir(agencias.find(a => a.codigo === b.dataset.codigo)));
    $('btnCercana').disabled = !origen;
  }

  // ---------- Ubicación del cliente ----------
  function ponerOrigen(latlng, texto) {
    origen = latlng;
    if (marcadorYo) marcadorYo.setLatLng(latlng); else marcadorYo = L.marker(latlng, { icon: iconoYo, title: 'Usted está aquí' }).addTo(mapa);
    marcadorYo.bindPopup('Usted está aquí').openPopup();
    $('avisoMapa').textContent = texto;
    tiempos = null;
    pintarLista();
    if (destino) calcularRutas();
    compararAgencias(texto);
  }

  // ---------- Comparación de agencias por tiempo de viaje (OSRM Table API) ----------
  // Una sola consulta da el tiempo y la distancia en auto desde el cliente hasta todas las agencias.
  async function compararAgencias(texto) {
    const desde = origen;
    const url = 'https://router.project-osrm.org/table/v1/driving/'
      + [`${desde.lng},${desde.lat}`, ...agencias.map(a => `${a.longitud},${a.latitud}`)].join(';')
      + '?sources=0&destinations=' + agencias.map((_, i) => i + 1).join(';') + '&annotations=duration,distance';
    try {
      const r = await fetch(url);
      const json = await r.json();
      if (json.code !== 'Ok') throw new Error(json.message || json.code);
      if (desde !== origen) return; // el usuario marcó otra ubicación mientras tanto
      tiempos = {};
      agencias.forEach((a, i) => {
        const dur = json.durations[0][i], dis = json.distances[0][i];
        if (dur != null) tiempos[a.codigo] = { duration: dur, distance: dis };
      });
      $('avisoMapa').textContent = texto + ' Agencias comparadas por tiempo de viaje en auto (OSRM).';
      pintarLista();
      if (!destino) { const mejor = masConveniente(); if (mejor) elegir(mejor); }
    } catch (e) {
      if (desde === origen) $('avisoMapa').textContent = texto + ' No se pudo comparar con OSRM; se ordena en línea recta.';
    }
  }

  /** La agencia de menor tiempo de viaje; sin comparación, la más cercana en línea recta. */
  function masConveniente() {
    if (tiempos) {
      const con = agencias.filter(a => tiempos[a.codigo]);
      if (con.length) return con.reduce((m, a) => tiempos[a.codigo].duration < tiempos[m.codigo].duration ? a : m);
    }
    return agencias.reduce((m, a) => km(origen, { lat: a.latitud, lng: a.longitud }) < km(origen, { lat: m.latitud, lng: m.longitud }) ? a : m);
  }

  $('btnUbicacion').onclick = () => {
    if (!navigator.geolocation || !window.isSecureContext) {
      $('avisoMapa').textContent = 'El GPS del navegador solo funciona con https o en localhost: haga clic en el mapa para marcar su ubicación.';
      return;
    }
    $('avisoMapa').textContent = 'Buscando su ubicación…';
    navigator.geolocation.getCurrentPosition(
      p => { const ll = L.latLng(p.coords.latitude, p.coords.longitude); mapa.setView(ll, 13); ponerOrigen(ll, `Ubicación del GPS (precisión ±${Math.round(p.coords.accuracy)} m).`); },
      e => { $('avisoMapa').textContent = 'No se obtuvo la ubicación (' + e.message + '). Haga clic en el mapa para marcarla.'; },
      { enableHighAccuracy: true, timeout: 15000 });
  };
  mapa.on('click', e => ponerOrigen(e.latlng, 'Ubicación marcada en el mapa.'));

  $('btnCercana').onclick = () => {
    if (origen) elegir(masConveniente());
  };

  // ---------- Agencia elegida ----------
  function elegir(a) {
    destino = a;
    $('destinoRuta').textContent = 'a ' + a.nombre;
    $('agenciaDetalle').innerHTML = `
      <div class="agencia-ficha">
        <strong>${esc(a.nombre)}</strong>
        <span>${esc(a.direccion)}, ${esc(a.ciudad)} (${esc(a.provincia)})</span>
        <span>☎ ${esc(a.telefono || 'No disponible')} · ✉ ${esc(a.correo || '—')}</span>
        <span>🕘 ${esc(a.horario || 'No disponible')}</span>
        <span>🛎 ${esc(a.servicios || 'No disponibles')}</span>
      </div>`;
    marcadores[agencias.indexOf(a)].openPopup();
    pintarLista();
    if (origen) calcularRutas(); else $('rutas').innerHTML = '<p class="ayuda">Ahora marque su ubicación (botón o clic en el mapa).</p>';
  }

  // ---------- Rutas con OSRM ----------
  async function calcularRutas() {
    $('rutas').innerHTML = '<p class="ayuda">Calculando rutas…</p>';
    const url = 'https://router.project-osrm.org/route/v1/driving/'
      + `${origen.lng},${origen.lat};${destino.longitud},${destino.latitud}`
      + '?alternatives=true&overview=full&geometries=geojson&steps=true';
    try {
      const r = await fetch(url);
      const json = await r.json();
      if (json.code !== 'Ok' || !json.routes.length) throw new Error(json.message || 'sin rutas');
      rutas = json.routes;
      pintarRutas(mejorIndice());
    } catch (e) {
      $('rutas').innerHTML = `<p class="mensaje-error izquierda">No se pudo calcular la ruta con OSRM (${esc(e.message)}).</p>`;
    }
  }

  /** La mejor ruta es la de menor tiempo; si empatan en tiempo, la más corta. */
  function mejorIndice() {
    return rutas.reduce((m, r, i) => (r.duration < rutas[m].duration || (r.duration === rutas[m].duration && r.distance < rutas[m].distance)) ? i : m, 0);
  }

  function pintarRutas(elegida) {
    capasRuta.forEach(c => mapa.removeLayer(c));
    const mejor = mejorIndice();
    capasRuta = rutas.map((r, i) => L.geoJSON(r.geometry, {
      style: { color: i === elegida ? '#0d6efd' : '#8a94a6', weight: i === elegida ? 7 : 5, opacity: i === elegida ? .9 : .6, dashArray: i === elegida ? null : '8 8' }
    }).addTo(mapa));
    capasRuta[elegida].bringToFront();
    mapa.fitBounds(capasRuta[elegida].getBounds().pad(0.2));

    $('rutas').innerHTML = rutas.map((r, i) => `
      <button type="button" class="ruta ${i === elegida ? 'activa' : ''}" data-i="${i}">
        <strong>Ruta ${i + 1}${i === mejor ? ' · <span class="chip-mejor">Mejor ruta</span>' : ''}</strong>
        <span>${(r.distance / 1000).toFixed(1)} km · ${Math.round(r.duration / 60)} min</span>
      </button>`).join('') + (rutas.length === 1 ? '<p class="ayuda pequena">OSRM no encontró rutas alternativas para este trayecto.</p>' : '');
    document.querySelectorAll('#rutas .ruta').forEach(b => b.onclick = () => pintarRutas(+b.dataset.i));
    pintarPasos(rutas[elegida]);
  }

  // ---------- Indicaciones paso a paso ----------
  const GIROS = { left: 'a la izquierda', right: 'a la derecha', 'slight left': 'levemente a la izquierda', 'slight right': 'levemente a la derecha',
    'sharp left': 'cerrado a la izquierda', 'sharp right': 'cerrado a la derecha', straight: 'recto', uturn: 'en U' };
  function instruccion(s) {
    const via = s.name ? ' por ' + s.name : '';
    const giro = GIROS[s.maneuver.modifier] || '';
    switch (s.maneuver.type) {
      case 'depart': return 'Salga' + via;
      case 'arrive': return 'Llegó a la agencia ' + destino.nombre;
      case 'turn': case 'end of road': return 'Gire ' + giro + via;
      case 'roundabout': case 'rotary': return 'En el redondel tome la salida ' + (s.maneuver.exit || '') + via;
      case 'merge': case 'on ramp': return 'Incorpórese' + via;
      case 'off ramp': return 'Tome la salida' + via;
      case 'fork': return 'En la bifurcación siga ' + giro + via;
      default: return 'Continúe ' + giro + via;
    }
  }
  function pintarPasos(ruta) {
    const pasos = ruta.legs.flatMap(l => l.steps);
    $('pasos').innerHTML = pasos.map(s => `<li>${esc(instruccion(s))} <small>${s.distance >= 1000 ? (s.distance / 1000).toFixed(1) + ' km' : Math.round(s.distance) + ' m'}</small></li>`).join('');
    $('indicaciones').hidden = false;
  }

  pintarLista();
})();
