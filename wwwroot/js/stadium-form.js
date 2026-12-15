(function ($) {
    'use strict';

    $(function () {
        const $mapInput = $('#mapUrlInput');
        const $fileInput = $('#stadiumFileInput');
        const $serverError = $('#stadiumServerError');

        function showToastError(message) {
            const $wrapper = $('<div>', { class: 'position-fixed bottom-0 end-0 p-3' }).css('z-index', 1100);
            const $toast = $('<div>', {
                class: 'toast show align-items-center text-white bg-danger border-0 shadow-lg',
                role: 'alert'
            });
            const $body = $('<div>', { class: 'toast-body fw-bold' }).append(
                $('<i>', { class: 'bi bi-exclamation-triangle-fill me-2', 'aria-hidden': 'true' }),
                $('<span>').text(message)
            );
            const $close = $('<button>', {
                type: 'button',
                class: 'btn-close btn-close-white me-2 m-auto',
                'data-bs-dismiss': 'toast',
                'aria-label': 'Close'
            });
            $toast.append($('<div>', { class: 'd-flex' }).append($body, $close));
            $wrapper.append($toast).appendTo('body');
            window.setTimeout(() => $wrapper.remove(), 5000);
        }

        function extractMapUrl() {
            const value = String($mapInput.val() || '');
            if (!value.includes('<iframe') || !value.includes('src=')) return;

            const parsedElements = $.parseHTML(value, document, false) || [];
            const $parsed = $('<div>').append(parsedElements);
            const src = $parsed.find('iframe').first().attr('src');
            if (src) $mapInput.val(src);
        }

        function previewImage(file) {
            if (!file) return;
            const reader = new FileReader();
            reader.onload = event => {
                $('#stadiumImgPreview').attr('src', event.target.result);
                $('#uploadPlaceholder').addClass('d-none');
                $('#imagePreviewContainer').removeClass('d-none');
            };
            reader.readAsDataURL(file);
        }

        function preventInvalidNumberKeys(event) {
            if (['-', 'e', '+'].includes(event.key)) event.preventDefault();
        }

        function updateCapacityPreview() {
            let zoneA = parseInt($('#zoneAInput').val(), 10) || 0;
            let zoneB = parseInt($('#zoneBInput').val(), 10) || 0;
            let capacity = parseInt($('#totalCapacityInput').val(), 10) || 0;

            if (zoneA < 0) { zoneA = 0; $('#zoneAInput').val(0); }
            if (zoneB < 0) { zoneB = 0; $('#zoneBInput').val(0); }
            if (capacity < 0) { capacity = 0; $('#totalCapacityInput').val(0); }

            const zoneSum = zoneA + zoneB;
            $('#zoneAPreview').text(`${zoneA.toLocaleString()} Seats`);
            $('#zoneBPreview').text(`${zoneB.toLocaleString()} Seats`);
            $('#totalSumDisplay').text(`${zoneSum.toLocaleString()} / ${capacity.toLocaleString()}`);

            const exceedsCapacity = capacity > 0 && zoneSum > capacity;
            $('#capacityWarning').toggle(exceedsCapacity);
            $('#totalSumDisplay').toggleClass('text-danger', exceedsCapacity).toggleClass('text-warning', !exceedsCapacity);
            $('#submitBtn').prop('disabled', exceedsCapacity);
        }

        const serverError = $serverError.data('message');
        if (serverError) showToastError(String(serverError));

        $mapInput.on('input paste', extractMapUrl);
        $fileInput.on('change', function () { previewImage(this.files[0]); });
        $('input[type="number"]').on('keydown', preventInvalidNumberKeys);
        $('#zoneAInput, #zoneBInput, #totalCapacityInput').on('input', updateCapacityPreview);
        updateCapacityPreview();
    });
})(jQuery);
