// Rastreo rápido en la landing: consulta GET /api/rastreo/{codigo} con fetch y
// muestra un resumen sin recargar la página. Si no hay JavaScript, el formulario
// funciona igual (GET /rastreo?codigo=...): mejora progresiva.
// Todo el texto que viene del servidor se inserta con textContent, nunca innerHTML (evita XSS).
(() => {
    'use strict';

    const formulario = document.querySelector('[data-rastreo-rapido]');
    const resultado = document.getElementById('resultado-rastreo');
    if (!formulario || !resultado) return;

    const patron = /^EY-\d{4}-\d{6}$/;
    const iconos = {
        Registrado: 'bi-clipboard-check', Recogido: 'bi-box-seam', EnTransito: 'bi-building',
        EnReparto: 'bi-truck', Entregado: 'bi-check-circle-fill',
        Incidencia: 'bi-exclamation-triangle-fill', Devuelto: 'bi-arrow-return-left'
    };
    const fechaHora = new Intl.DateTimeFormat('es-PE', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Lima' });
    const fechaLarga = new Intl.DateTimeFormat('es-PE', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' });

    const el = (etiqueta, clase, texto) => {
        const nodo = document.createElement(etiqueta);
        if (clase) nodo.className = clase;
        if (texto !== undefined) nodo.textContent = texto;
        return nodo;
    };

    const mostrar = (...nodos) => {
        resultado.replaceChildren(...nodos);
        resultado.hidden = false;
    };

    const mensaje = (icono, titulo, detalle) => {
        const caja = el('div', 'tarjeta p-4 d-flex gap-3 align-items-start text-body');
        caja.append(el('i', `bi ${icono} fs-3 text-warning`));
        const textos = el('div');
        textos.append(el('p', 'fw-semibold mb-1', titulo), el('p', 'texto-suave mb-0 small', detalle));
        caja.append(textos);
        return caja;
    };

    const barra = (alto, ancho) => {
        const nodo = el('div', 'skeleton mb-2');
        nodo.style.height = alto;
        nodo.style.width = ancho;
        return nodo;
    };

    const cargando = () => {
        const caja = el('div', 'tarjeta p-4');
        caja.setAttribute('aria-busy', 'true');
        caja.append(barra('1.6rem', '45%'), barra('1rem', '80%'), barra('1rem', '60%'));
        return caja;
    };

    const resumen = (envio) => {
        const caja = el('div', 'tarjeta p-4 text-body');

        const cabecera = el('div', 'd-flex flex-wrap justify-content-between align-items-center gap-2 mb-3');
        cabecera.append(el('span', 'titulo fs-5', envio.codigo));
        const badge = el('span', `badge-estado estado-${envio.estado.toLowerCase()}`);
        badge.append(el('i', `bi ${iconos[envio.estado] ?? 'bi-circle'}`), document.createTextNode(envio.estadoTexto));
        cabecera.append(badge);
        caja.append(cabecera);

        if (envio.anulado) {
            caja.append(el('p', 'text-danger fw-semibold', 'Este envío fue anulado.'));
        }

        const ultimo = envio.eventos[0];
        if (ultimo) {
            caja.append(el('p', 'mb-1', ultimo.descripcion));
            caja.append(el('p', 'texto-suave small mb-3', fechaHora.format(new Date(ultimo.fecha))));
        }

        const datos = el('p', 'small mb-3');
        const textoEntrega = envio.fechaEntrega
            ? `Entregado el ${fechaHora.format(new Date(envio.fechaEntrega))}`
            : `Entrega estimada: ${fechaLarga.format(new Date(envio.fechaEntregaEstimada + 'T00:00:00Z'))}`;
        datos.append(el('i', 'bi bi-geo-alt me-1'), document.createTextNode(`${envio.distrito} · ${envio.servicio} · ${textoEntrega}`));
        caja.append(datos);

        const enlace = el('a', 'btn btn-azul btn-sm', 'Ver seguimiento completo ');
        enlace.href = `/rastreo/${encodeURIComponent(envio.codigo)}`;
        enlace.append(el('i', 'bi bi-arrow-right'));
        caja.append(enlace);
        return caja;
    };

    // Enlaces "prueba con este código": rellenan el buscador en vez de cambiar de página.
    document.querySelectorAll('[data-ejemplo]').forEach((enlace) => {
        enlace.addEventListener('click', (evento) => {
            evento.preventDefault();
            formulario.elements.namedItem('codigo').value = enlace.dataset.ejemplo;
            formulario.requestSubmit();
        });
    });

    formulario.addEventListener('submit', async (evento) => {
        const campo = formulario.elements.namedItem('codigo');
        const codigo = campo.value.trim().toUpperCase();
        evento.preventDefault();

        if (!patron.test(codigo)) {
            mostrar(mensaje('bi-info-circle', 'Revisa el código', 'Tiene el formato EY-AAAA-NNNNNN, por ejemplo EY-2026-000001.'));
            campo.focus();
            return;
        }

        mostrar(cargando());
        try {
            const respuesta = await fetch(`/api/rastreo/${encodeURIComponent(codigo)}`, { headers: { Accept: 'application/json' } });
            if (respuesta.ok) {
                mostrar(resumen(await respuesta.json()));
            } else if (respuesta.status === 404) {
                mostrar(mensaje('bi-search', `No encontramos ${codigo}`, 'Verifica el código que aparece en tu guía de envío.'));
            } else if (respuesta.status === 429) {
                mostrar(mensaje('bi-hourglass-split', 'Demasiadas consultas', 'Espera un minuto y vuelve a intentarlo.'));
            } else {
                throw new Error(`HTTP ${respuesta.status}`);
            }
        } catch {
            // Si la API falla, se usa la página de rastreo normal.
            window.location.href = `/rastreo/${encodeURIComponent(codigo)}`;
        }
    });
})();
