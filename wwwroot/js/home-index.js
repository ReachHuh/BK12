(function ($) {
    'use strict';

    window.openStadiumMapModal = function (button) {
        const $button = $(button);
        const mapName = $button.attr('data-stadium') || 'Stadium Location';
        const mapData = $.trim($button.attr('data-map') || '');
        const $container = $('#indexMapFrameContainer');
        const $modal = $('#indexMapModal');
        if (!$container.length || !$modal.length) return;

        $('#indexMapModalLabel').text(mapName);

        if (!mapData) {
            $container.html(`
                <div class="d-flex flex-column align-items-center justify-content-center h-100 gap-3">
                    <i class="bi bi-map text-warning" style="font-size: 48px;"></i>
                    <div class="fw-semibold">Map Unavailable</div>
                    <div class="text-white-50 small">Location information has not been provided.</div>
                </div>`);
        } else if (mapData.toLowerCase().includes('<iframe')) {
            $container.html(mapData);
        } else {
            const $frame = $('<iframe>', {
                src: mapData,
                allowfullscreen: '',
                loading: 'lazy',
                referrerpolicy: 'strict-origin-when-cross-origin'
            });
            $container.empty().append($frame);
        }

        bootstrap.Modal.getOrCreateInstance($modal[0]).show();
    };

    $(function () {
        $('#indexMapModal').on('hidden.bs.modal', function () {
            $('#indexMapFrameContainer').empty();
        });
    });
})(jQuery);
