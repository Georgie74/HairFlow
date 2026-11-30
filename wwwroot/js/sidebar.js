(function () {
    'use strict';
    var COLLAPSED_KEY = 'hf-sidebar-collapsed';
    var sidebar = document.getElementById('app-sidebar');
    var desktopBtn = document.getElementById('sidebar-toggle');
    var mobileBtn = document.getElementById('sidebar-mobile-btn');
    var overlay = document.getElementById('sidebar-overlay');
    if (!sidebar) return;

    // Estado inicial: usar localStorage; por defecto contraído si < 1024px
    var savedState = localStorage.getItem(COLLAPSED_KEY);
    var startCollapsed = savedState === '1' || (savedState === null && window.innerWidth < 1024);

    // Aplicar sin transición para evitar parpadeo inicial
    sidebar.classList.add('sidebar-no-transition');
    if (startCollapsed) {
        sidebar.classList.add('sidebar-collapsed');
        if (desktopBtn) {
            desktopBtn.setAttribute('aria-expanded', 'false');
            desktopBtn.setAttribute('aria-label', 'Expandir menú');
        }
    }
    void sidebar.offsetWidth;
    sidebar.classList.remove('sidebar-no-transition');

    // Alternar en escritorio / tablet
    if (desktopBtn) {
        desktopBtn.addEventListener('click', function () {
            var isNowCollapsed = sidebar.classList.toggle('sidebar-collapsed');
            desktopBtn.setAttribute('aria-expanded', isNowCollapsed ? 'false' : 'true');
            desktopBtn.setAttribute('aria-label', isNowCollapsed ? 'Expandir menú' : 'Contraer menú');
            localStorage.setItem(COLLAPSED_KEY, isNowCollapsed ? '1' : '0');
        });
    }

    // Menú móvil
    function openMobile() {
        sidebar.classList.add('sidebar-mobile-open');
        if (overlay) {
            overlay.classList.add('active');
            overlay.removeAttribute('aria-hidden');
        }
        if (mobileBtn) mobileBtn.setAttribute('aria-expanded', 'true');
        var first = sidebar.querySelector('a[href], button:not([disabled])');
        if (first) first.focus();
    }

    function closeMobile() {
        sidebar.classList.remove('sidebar-mobile-open');
        if (overlay) {
            overlay.classList.remove('active');
            overlay.setAttribute('aria-hidden', 'true');
        }
        if (mobileBtn) {
            mobileBtn.setAttribute('aria-expanded', 'false');
            mobileBtn.focus();
        }
    }

    if (mobileBtn) mobileBtn.addEventListener('click', openMobile);
    if (overlay) overlay.addEventListener('click', closeMobile);

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && sidebar.classList.contains('sidebar-mobile-open')) {
            closeMobile();
        }
    });

    sidebar.querySelectorAll('.sidebar-link').forEach(function (link) {
        link.addEventListener('click', function () {
            if (window.innerWidth < 768 && sidebar.classList.contains('sidebar-mobile-open')) {
                closeMobile();
            }
        });
    });
})();
