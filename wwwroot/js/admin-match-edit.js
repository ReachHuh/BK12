(function ($) {
    'use strict';

    $(function () {
        const $form = $('#matchEditForm');
        const $error = $('#clientValidationError');
        if (!$form.length || !$error.length) return;

        $form.on('submit', function (event) {
            const homeClub = $('#Home_Club').val();
            const awayClub = $('#Away_Club').val();

            if (homeClub && awayClub && homeClub === awayClub) {
                event.preventDefault();
                $error.text('Home club and Away club cannot be the same.').removeClass('d-none');
                return;
            }

            $error.addClass('d-none');
        });
    });
})(jQuery);
