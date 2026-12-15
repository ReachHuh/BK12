(function ($) {
    'use strict';

    $(function () {
        const menuStorageKey = 'adminMenuOpen';
        const $adminMenu = $('#adminMenu');
        const $adminMenuToggle = $('#adminMenuToggle');
        const $sidebar = $('#mainSidebar');
        const $drawerToggle = $('#mobileSidebarToggle');
        const $backdrop = $('#mobileSidebarBackdrop');

        function setMenuOpen(open) {
            $adminMenu.toggleClass('open', open);
            $adminMenuToggle.attr('aria-expanded', String(open));
            try {
                window.localStorage.setItem(menuStorageKey, open ? '1' : '0');
            } catch (error) {
                // Storage may be unavailable in private or restricted browser contexts.
            }
        }

        if ($adminMenu.length && $adminMenuToggle.length) {
            try {
                const savedState = window.localStorage.getItem(menuStorageKey);
                if (savedState !== null) setMenuOpen(savedState === '1');
            } catch (error) {
                // Keep the server-rendered default when storage is unavailable.
            }

            $adminMenuToggle.on('click', function () {
                setMenuOpen(!$adminMenu.hasClass('open'));
            });
        }

        if (!$sidebar.length || !$drawerToggle.length || !$backdrop.length) return;

        const mobileQuery = window.matchMedia('(max-width: 768px)');

        function setDrawerOpen(open) {
            const shouldOpen = mobileQuery.matches && open;
            $sidebar.toggleClass('is-open', shouldOpen)
                .attr('aria-hidden', String(mobileQuery.matches && !shouldOpen))
                .prop('inert', mobileQuery.matches && !shouldOpen);
            $drawerToggle.attr({
                'aria-expanded': String(shouldOpen),
                'aria-label': shouldOpen ? 'Close navigation' : 'Open navigation'
            }).html(shouldOpen
                ? '<i class="bi bi-x-lg" aria-hidden="true"></i>'
                : '<i class="bi bi-list" aria-hidden="true"></i>');
            $backdrop.prop('hidden', !shouldOpen).toggleClass('is-visible', shouldOpen);
            $('body').toggleClass('sidebar-open', shouldOpen);
        }

        $drawerToggle.on('click', function () {
            setDrawerOpen(!$sidebar.hasClass('is-open'));
        });

        $backdrop.on('click', function () {
            setDrawerOpen(false);
            $drawerToggle.trigger('focus');
        });

        $sidebar.on('click', 'a', function () {
            setDrawerOpen(false);
        });

        $(document).on('keydown', function (event) {
            if (event.key === 'Escape' && $sidebar.hasClass('is-open')) {
                setDrawerOpen(false);
                $drawerToggle.trigger('focus');
            }
        });

        mobileQuery.addEventListener('change', function () {
            setDrawerOpen(false);
        });

        setDrawerOpen(false);
    });
})(jQuery);
