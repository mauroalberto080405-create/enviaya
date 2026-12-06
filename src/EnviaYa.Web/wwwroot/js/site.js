// Comportamiento común a todas las páginas.
(() => {
    'use strict';

    // ---- Modo claro / oscuro (el tema inicial se fija en <head> para evitar parpadeo) ----
    const raiz = document.documentElement;
    const boton = document.getElementById('btn-tema');

    const pintarBoton = () => {
        if (!boton) return;
        const oscuro = raiz.getAttribute('data-bs-theme') === 'dark';
        boton.querySelector('i').className = oscuro ? 'bi bi-sun' : 'bi bi-moon-stars';
        boton.setAttribute('aria-label', oscuro ? 'Cambiar a modo claro' : 'Cambiar a modo oscuro');
    };

    boton?.addEventListener('click', () => {
        const nuevo = raiz.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        raiz.setAttribute('data-bs-theme', nuevo);
        localStorage.setItem('ey-tema', nuevo);
        pintarBoton();
        document.dispatchEvent(new Event('ey:tema')); // p. ej. los gráficos del panel se redibujan
    });
    pintarBoton();

    // ---- Avisos (toasts) que el servidor dejó en TempData ----
    document.querySelectorAll('.toast.aviso').forEach((t) => bootstrap.Toast.getOrCreateInstance(t).show());

    // ---- Evita que la rueda del mouse cambie un número sin querer (peso, etc.) ----
    // Si el campo tiene el foco y se hace scroll encima, el navegador sube/baja el valor.
    document.addEventListener('wheel', (e) => {
        if (e.target instanceof HTMLInputElement && e.target.type === 'number' && e.target === document.activeElement) {
            e.target.blur();
        }
    }, { passive: true });

    // ---- Mostrar / ocultar contraseña (data-mostrar-clave="idDelInput") ----
    document.querySelectorAll('[data-mostrar-clave]').forEach((btn) => {
        btn.addEventListener('click', () => {
            const input = document.getElementById(btn.dataset.mostrarClave);
            const visible = input.type === 'text';
            input.type = visible ? 'password' : 'text';
            btn.querySelector('i').className = visible ? 'bi bi-eye' : 'bi bi-eye-slash';
            btn.setAttribute('aria-label', visible ? 'Mostrar contraseña' : 'Ocultar contraseña');
        });
    });

    // ---- Captcha Turnstile (data-turnstile + data-sitekey, ver _Captcha.cshtml) ----
    // El script de Cloudflare se carga solo en las páginas que lo usan, y el widget se dibuja
    // "explícitamente" para elegir el tema (claro/oscuro) del sitio y el idioma español.
    const cajasCaptcha = document.querySelectorAll('[data-turnstile]');
    if (cajasCaptcha.length) {
        window.eyTurnstileListo = () => cajasCaptcha.forEach((caja) => window.turnstile.render(caja, {
            sitekey: caja.dataset.sitekey,
            theme: raiz.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light',
            language: 'es'
        }));
        const script = document.createElement('script');
        script.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit&onload=eyTurnstileListo';
        script.async = true;
        document.head.appendChild(script);
    }

    // ---- Botones "copiar" (data-copiar="texto") ----
    document.querySelectorAll('[data-copiar]').forEach((btn) => {
        btn.addEventListener('click', async () => {
            try {
                await navigator.clipboard.writeText(btn.dataset.copiar);
                const icono = btn.querySelector('i');
                icono.className = 'bi bi-check2';
                setTimeout(() => { icono.className = 'bi bi-copy'; }, 1500);
            } catch {
                // Sin permiso de portapapeles: no pasa nada, el código sigue visible.
            }
        });
    });
})();
