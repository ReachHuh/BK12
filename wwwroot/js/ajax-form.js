(function ($) {
    'use strict';

    function showFeedback($form, message, success) {
        let $feedback = $form.children('[data-ajax-feedback]').first();
        if (!$feedback.length) {
            $feedback = $('<div>', { 'data-ajax-feedback': '', class: 'alert d-none', role: 'status' });
            $form.prepend($feedback);
        }

        $feedback
            .removeClass('d-none alert-success alert-danger')
            .addClass(success ? 'alert-success' : 'alert-danger')
            .text(message || (success ? 'Request completed.' : 'The request could not be completed.'));
    }

    function errorMessage(xhr) {
        const response = xhr.responseJSON || {};
        if (response.message) return response.message;

        const errors = response.errors || {};
        const firstError = Object.keys(errors).reduce((found, key) => found || (errors[key] || [])[0], '');
        return firstError || 'The request could not be completed. Please try again.';
    }

    $(document).on('submit', 'form[data-ajax-form]', function (event) {
        event.preventDefault();

        const $form = $(this);
        if ($form.data('validator') && !$form.valid()) return;
        if ($form.data('ajaxBusy')) return;

        const submitter = event.originalEvent && event.originalEvent.submitter;
        const $button = $form.find(':submit').first();
        const originalMarkup = $button.html();
        const multipart = String($form.attr('enctype') || '').toLowerCase() === 'multipart/form-data';
        let requestData;
        if (multipart) {
            requestData = new FormData($form[0]);
            if (submitter && submitter.name) requestData.append(submitter.name, submitter.value);
        } else {
            const fields = $form.serializeArray();
            if (submitter && submitter.name) fields.push({ name: submitter.name, value: submitter.value });
            requestData = $.param(fields);
        }

        const request = multipart
            ? AjaxHelper.postForm($form.attr('action'), requestData, { $scope: $form })
            : AjaxHelper.post($form.attr('action'), requestData, { $scope: $form });

        $form.data('ajaxBusy', true);
        $button.prop('disabled', true);
        if ($button.length) $button.text($button.data('loadingText') || 'Please wait…');

        request.done(function (response) {
            if (!response || response.success !== true) {
                showFeedback($form, response && response.message, false);
                return;
            }

            showFeedback($form, response.message, true);
            if (response.redirectUrl) {
                window.location.assign(response.redirectUrl);
            } else if (response.reload) {
                window.location.reload();
            }
        }).fail(function (xhr) {
            showFeedback($form, errorMessage(xhr), false);
        }).always(function () {
            $form.data('ajaxBusy', false);
            $button.prop('disabled', false).html(originalMarkup);
        });
    });
})(jQuery);
