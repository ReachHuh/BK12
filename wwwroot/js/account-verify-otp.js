(function ($) {
    'use strict';

    $(function () {
        const $boxes = $('.otp-box');
        if (!$boxes.length) return;

        function focusBox(index) {
            $boxes.eq(Math.max(0, Math.min(index, $boxes.length - 1))).trigger('focus');
        }

        function handleInput() {
            const index = $boxes.index(this);
            const digit = String($(this).val() || '').replace(/[^0-9]/g, '').slice(0, 1);
            $(this).val(digit);
            if (digit && index < $boxes.length - 1) focusBox(index + 1);
        }

        function handleKeydown(event) {
            const index = $boxes.index(this);
            if (event.key === 'Backspace' && !$(this).val() && index > 0) focusBox(index - 1);
        }

        function handlePaste(event) {
            const clipboard = event.originalEvent?.clipboardData || window.clipboardData;
            const pastedDigits = clipboard?.getData('text').replace(/[^0-9]/g, '') || '';
            if (!pastedDigits) return;

            event.preventDefault();
            const index = $boxes.index(this);
            pastedDigits.slice(0, $boxes.length - index).split('').forEach((digit, offset) => {
                $boxes.eq(index + offset).val(digit);
            });
            focusBox(index + pastedDigits.length);
        }

        $boxes.on('input', handleInput).on('keydown', handleKeydown).on('paste', handlePaste);

        $('#resendOtpLink').on('click', function (event) {
            event.preventDefault();
            const $link = $(this);
            $link.text('Sent!');
            window.setTimeout(() => $link.text('Resend OTP'), 3000);
        });
    });
})(jQuery);
