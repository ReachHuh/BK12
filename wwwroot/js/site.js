(function ($) {
    'use strict';

    function closeSplitMenus(except) {
        $('[data-bk-split].is-open').each(function () {
            const $menu = $(this);
            if (except && $menu.is(except)) return;

            $menu.removeClass('is-open')
                .find('[data-bk-split-toggle]')
                .attr('aria-expanded', 'false');
        });
    }

    function handleSplitMenuClick(event) {
        const $target = $(event.target);
        const $toggle = $target.closest('[data-bk-split-toggle]');

        if ($toggle.length) {
            event.preventDefault();
            event.stopPropagation();

            const $menu = $toggle.closest('[data-bk-split]');
            const shouldOpen = !$menu.hasClass('is-open');
            closeSplitMenus(shouldOpen ? $menu : null);
            $menu.toggleClass('is-open', shouldOpen);
            $toggle.attr('aria-expanded', String(shouldOpen));
            return;
        }

        if ($target.closest('.bk-split-flyout').length && !$target.closest('button[type="submit"]').length) {
            event.stopPropagation();
        }
    }

    // Keep capture phase so split-menu clicks are handled before Bootstrap dropdowns.
    document.addEventListener('click', handleSplitMenuClick, true);

    $(document)
        .on('keydown.siteSplitMenu', function (event) {
            if (event.key === 'Escape' && $('[data-bk-split].is-open').length) {
                closeSplitMenus();
            }
        })
        .on('hidden.bs.dropdown.siteSplitMenu', function () {
            closeSplitMenus();
        });

    $(function () {
        const $flashToast = $('#flashToast');
        if ($flashToast.length && window.bootstrap) {
            bootstrap.Toast.getOrCreateInstance($flashToast[0]).show();
        }
    });
})(jQuery);
