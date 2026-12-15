(function ($) {
    'use strict';

    $(function () {
        const $clubSelect = $('#selectedClubDropdown');
        const $logoPreview = $('#claimLogoPreview');
        const $descriptionPreview = $('#claimClubDesc');
        if (!$clubSelect.length || !$logoPreview.length || !$descriptionPreview.length) return;

        function updateClubPreview() {
            const $option = $clubSelect.find(':selected');
            const logoUrl = $option.attr('data-logo');
            const description = $option.attr('data-desc');

            if ($clubSelect.val() && logoUrl) {
                $logoPreview.attr('src', logoUrl);
                $descriptionPreview.text(description || 'No description available.');
            } else {
                $logoPreview.attr('src', '/images/default-club.png');
                $descriptionPreview.text('Select a club to view details');
            }
        }

        $clubSelect.on('change', updateClubPreview);
    });
})(jQuery);
