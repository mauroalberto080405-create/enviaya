// Gráficos del panel (Chart.js). Si Chart.js no carga, la página sigue sirviendo:
// las cifras son HTML y cada gráfico tiene su tabla de datos.
(() => {
    'use strict';

    const nodo = document.getElementById('datos-panel');
    if (!nodo || !window.Chart) return;

    const datos = JSON.parse(nodo.textContent);
    const raiz = document.documentElement;
    const sinMovimiento = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Colores por modo. Los dos de las series están validados para daltonismo en claro y oscuro;
    // el texto usa los colores de texto del sitio, nunca el de la serie.
    const colores = () => {
        const oscuro = raiz.getAttribute('data-bs-theme') === 'dark';
        const css = getComputedStyle(raiz);
        const v = (nombre) => css.getPropertyValue(nombre).trim();
        return {
            serie1: oscuro ? '#338ced' : '#257de0',
            serie2: oscuro ? '#e76624' : '#f47230',
            texto: v('--bs-body-color'),
            suave: v('--ey-texto-suave'),
            rejilla: v('--ey-borde'),
            superficie: v('--ey-superficie')
        };
    };

    // Línea vertical que sigue al cursor en el gráfico de líneas.
    const guia = {
        id: 'guia',
        afterDraw(chart) {
            const activo = chart.tooltip?.getActiveElements?.()[0];
            if (!activo) return;
            const { ctx, chartArea } = chart;
            ctx.save();
            ctx.strokeStyle = chart.options.plugins.guia.color;
            ctx.lineWidth = 1;
            ctx.beginPath();
            ctx.moveTo(activo.element.x, chartArea.top);
            ctx.lineTo(activo.element.x, chartArea.bottom);
            ctx.stroke();
            ctx.restore();
        }
    };

    // Nombre de cada serie al final de su línea: la identidad no depende solo del color.
    const etiquetaFinal = {
        id: 'etiquetaFinal',
        afterDatasetsDraw(chart) {
            const { ctx } = chart;
            const opciones = chart.options.plugins.etiquetaFinal;
            if (!opciones.mostrar) return;
            const puntos = chart.data.datasets
                .map((ds, i) => ({ ds, meta: chart.getDatasetMeta(i) }))
                .filter(({ meta }) => !meta.hidden && meta.data.length)
                .map(({ ds, meta }) => ({ texto: ds.label, color: ds.borderColor, x: meta.data.at(-1).x, y: meta.data.at(-1).y }))
                .sort((a, b) => a.y - b.y);
            // Si dos etiquetas quedan encimadas, se separan.
            for (let i = 1; i < puntos.length; i++) {
                if (puntos[i].y - puntos[i - 1].y < 16) puntos[i].y = puntos[i - 1].y + 16;
            }
            ctx.save();
            ctx.font = '600 12px Inter, system-ui, sans-serif';
            ctx.textBaseline = 'middle';
            puntos.forEach((p) => {
                ctx.fillStyle = p.color;
                ctx.fillRect(p.x + 6, p.y - 1, 10, 2);
                ctx.fillStyle = opciones.color;
                ctx.fillText(p.texto, p.x + 20, p.y);
            });
            ctx.restore();
        }
    };

    const ejes = (c, { horizontal = false } = {}) => {
        const valor = {
            beginAtZero: true,
            ticks: { color: c.suave, precision: 0 },
            grid: { color: c.rejilla },
            border: { display: false }
        };
        const categoria = {
            ticks: { color: c.suave, autoSkip: true, autoSkipPadding: 16, maxRotation: 0 },
            grid: { display: false },
            border: { color: c.rejilla }
        };
        return horizontal ? { x: valor, y: categoria } : { x: categoria, y: valor };
    };

    const tooltip = (c) => ({
        backgroundColor: c.superficie,
        titleColor: c.texto,
        bodyColor: c.texto,
        borderColor: c.rejilla,
        borderWidth: 1,
        padding: 10,
        boxPadding: 4,
        usePointStyle: true
    });

    const barras = (lienzo, conjunto, c) => new Chart(lienzo, {
        type: 'bar',
        data: {
            labels: conjunto.etiquetas,
            datasets: [{
                label: 'Envíos',
                data: conjunto.valores,
                backgroundColor: c.serie1,
                borderRadius: 4,
                borderSkipped: 'start', // solo se redondea el extremo del dato
                barPercentage: 0.8,
                categoryPercentage: 0.9
            }]
        },
        options: {
            indexAxis: 'y',
            responsive: true,
            maintainAspectRatio: false,
            animation: sinMovimiento ? false : undefined,
            plugins: { legend: { display: false }, tooltip: tooltip(c) }, // una sola serie: el título la nombra
            scales: ejes(c, { horizontal: true })
        }
    });

    // En pantallas angostas las etiquetas finales le quitan demasiado ancho al gráfico:
    // se ocultan y la leyenda (que siempre está) nombra las series.
    const ANCHO_MINIMO_ETIQUETAS = 480;
    const ajustarEtiquetas = (opciones, ancho) => {
        const mostrar = ancho >= ANCHO_MINIMO_ETIQUETAS;
        opciones.plugins.etiquetaFinal.mostrar = mostrar;
        opciones.layout.padding.right = mostrar ? 92 : 8;
    };

    let graficos = [];

    const dibujar = () => {
        graficos.forEach((g) => g.destroy());
        const c = colores();

        const linea = (etiqueta, valores, color) => ({
            label: etiqueta,
            data: valores,
            borderColor: color,
            backgroundColor: color,
            borderWidth: 2,
            cubicInterpolationMode: 'monotone', // curva suave que nunca pasa por debajo de 0 ni por encima del máximo
            pointRadius: 0,
            pointHoverRadius: 5,
            pointHoverBorderWidth: 2,
            pointHoverBorderColor: c.superficie,
            pointHitRadius: 12
        });

        const lienzoDias = document.getElementById('grafico-dias');
        const opcionesDias = {
            responsive: true,
            maintainAspectRatio: false,
            animation: sinMovimiento ? false : undefined,
            interaction: { mode: 'index', intersect: false }, // el tooltip muestra ambas series del día
            layout: { padding: { right: 92 } },              // espacio para las etiquetas finales
            onResize: (chart, tamano) => ajustarEtiquetas(chart.options, tamano.width),
            plugins: {
                legend: { position: 'top', align: 'end', labels: { color: c.texto, usePointStyle: true, boxWidth: 8, boxHeight: 8 } },
                tooltip: tooltip(c),
                guia: { color: c.rejilla },
                etiquetaFinal: { color: c.texto, mostrar: true }
            },
            scales: ejes(c)
        };
        ajustarEtiquetas(opcionesDias, lienzoDias.parentElement.clientWidth);

        graficos = [
            new Chart(lienzoDias, {
                type: 'line',
                data: {
                    labels: datos.dias.etiquetas,
                    datasets: [
                        linea('Registrados', datos.dias.registrados, c.serie1),
                        linea('Entregados', datos.dias.entregados, c.serie2)
                    ]
                },
                options: opcionesDias,
                plugins: [guia, etiquetaFinal]
            }),
            barras(document.getElementById('grafico-estados'), datos.estados, c),
            barras(document.getElementById('grafico-zonas'), datos.zonas, c)
        ];
    };

    dibujar();
    // site.js avisa cuando cambia el tema claro/oscuro: se redibuja con los colores del otro modo.
    document.addEventListener('ey:tema', dibujar);
})();
