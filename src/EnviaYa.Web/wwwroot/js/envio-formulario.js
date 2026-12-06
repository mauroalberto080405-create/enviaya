// Cotización en vivo del formulario de envío: llama a GET /api/tarifas/calcular
// mientras se elige distrito, servicio y peso. Solo es una vista previa:
// el servidor vuelve a calcular el costo al guardar.
(() => {
    'use strict';

    const panel = document.getElementById('cotizacion');
    const form = document.getElementById('form-envio');
    if (!panel || !form) return;

    const url = panel.dataset.url;
    const costo = document.getElementById('cot-costo');
    const detalle = document.getElementById('cot-detalle');
    const zona = document.getElementById('cot-zona');
    const fecha = document.getElementById('cot-fecha'); // no existe al editar

    const formatoFecha = new Intl.DateTimeFormat('es-PE', { weekday: 'long', day: 'numeric', month: 'long' });
    let controlador = null; // AbortController de la petición en curso
    let espera = null;      // temporizador del "debounce"

    const leer = () => ({
        distritoId: form.querySelector('[name="DistritoId"]').value,
        servicio: form.querySelector('[name="TipoServicio"]:checked')?.value,
        pesoKg: form.querySelector('[name="PesoKg"]').value
    });

    const pintar = ({ texto, nota, zonaTexto = '—', fechaTexto = '—', estado = '' }) => {
        costo.textContent = texto;
        detalle.textContent = nota;
        zona.textContent = zonaTexto;
        if (fecha) fecha.textContent = fechaTexto;
        panel.dataset.estado = estado; // '', 'cargando', 'ok' o 'error' (estilos en tema.css)
    };

    const cotizar = async () => {
        const { distritoId, servicio, pesoKg } = leer();
        const peso = Number(pesoKg);
        if (!distritoId || distritoId === '0' || !servicio || !pesoKg || !(peso > 0)) {
            pintar({ texto: 'S/ —', nota: 'Elige distrito, servicio y peso.' });
            return;
        }

        // Si llega otra tecla antes de que responda, se cancela la petición anterior:
        // así nunca se muestra una respuesta vieja encima de una nueva.
        controlador?.abort();
        controlador = new AbortController();
        panel.dataset.estado = 'cargando';

        const params = new URLSearchParams({ distritoId, servicio, pesoKg: String(peso) });
        try {
            const resp = await fetch(`${url}?${params}`, {
                headers: { Accept: 'application/json' },
                signal: controlador.signal
            });

            if (resp.status === 429) {
                pintar({ texto: 'S/ —', nota: 'Demasiadas consultas seguidas. Espera un momento.', estado: 'error' });
                return;
            }
            if (!resp.ok) {
                // ProblemDetails: el servidor explica qué falta o qué está mal.
                const problema = await resp.json().catch(() => null);
                const mensaje = problema?.detail
                    ?? Object.values(problema?.errors ?? {}).flat()[0]
                    ?? 'No se pudo calcular el costo.';
                pintar({ texto: 'S/ —', nota: mensaje, estado: 'error' });
                return;
            }

            const c = await resp.json();
            const kilosCobrados = Math.max(1, Math.ceil(peso));
            const texto = formatoFecha.format(new Date(`${c.fechaEntregaEstimada}T12:00:00`));
            const dias = c.diasEntrega === 1 ? '1 día hábil' : `${c.diasEntrega} días hábiles`;
            pintar({
                texto: `S/ ${Number(c.costo).toFixed(2)}`,
                nota: `${c.distrito} · se cobran ${kilosCobrados} kg · ${dias}`,
                zonaTexto: c.zona,
                fechaTexto: texto.charAt(0).toUpperCase() + texto.slice(1),
                estado: 'ok'
            });
        } catch (error) {
            if (error.name === 'AbortError') return; // reemplazada por una más nueva
            pintar({ texto: 'S/ —', nota: 'Sin conexión con el servidor. El costo se calculará al guardar.', estado: 'error' });
        }
    };

    // "Debounce": espera 300 ms sin cambios antes de llamar, para no enviar una petición por tecla.
    const programar = () => {
        clearTimeout(espera);
        espera = setTimeout(cotizar, 300);
    };

    form.querySelectorAll('[data-cotizar]').forEach((campo) => {
        campo.addEventListener('input', programar);
        campo.addEventListener('change', programar);
    });

    cotizar(); // al editar (o si el formulario volvió con errores) ya hay datos
})();
