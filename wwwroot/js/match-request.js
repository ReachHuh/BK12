(function ($) {
    'use strict';

    $(function () {
        const clubs = [
            { select: '#HomeClubSelect', name: '#HomeClubName', location: '#HomeClubLocation', image: '#HomeClubImg', dataImage: 'logo', fallback: '/images/placeholder-club.png' },
            { select: '#AwayClubSelect', name: '#AwayClubName', location: '#AwayClubLocation', image: '#AwayClubImg', dataImage: 'logo', fallback: '/images/placeholder-club.png' },
            { select: '#StadiumSelect', name: '#StadiumName', location: '#StadiumLocation', image: '#StadiumImg', dataImage: 'img', fallback: '/images/default-stadium.png' }
        ];

        function updatePreview(config) {
            const $select = $(config.select);
            if (!$select.length) return;

            const $option = $select.find(':selected');
            $(config.name).text($option.text());
            $(config.location).text($option.attr('data-location') || 'Phnom Penh, Cambodia');
            $(config.image).attr('src', $option.attr('data-' + config.dataImage) || config.fallback);
        }

        clubs.forEach(config => {
            $(config.select).on('change', () => updatePreview(config));
        });
    });
})(jQuery);
