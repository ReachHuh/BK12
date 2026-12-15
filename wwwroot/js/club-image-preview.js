(function ($) {
    'use strict';

    $(function () {
        const $fileInput = $('#logoFileInput');
        const $urlInput = $('#logoUrlInput');
        const $preview = $('#logoPreview');
        if (!$preview.length) return;

        function showUploadedImage(file) {
            if (!file) return;
            const reader = new FileReader();
            reader.onload = event => $preview.attr('src', event.target.result);
            reader.readAsDataURL(file);
            $urlInput.val('');
        }

        function showUrlImage() {
            const url = $.trim($urlInput.val() || '');
            if (url) {
                $preview.attr('src', url);
                $fileInput.val('');
                return;
            }

            $preview.attr('src', $preview.data('defaultLogo') || '/images/default-club.png');
        }

        $fileInput.on('change', function () {
            showUploadedImage(this.files[0]);
        });
        $urlInput.on('input', showUrlImage);
    });
})(jQuery);
