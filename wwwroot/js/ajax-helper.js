window.AjaxHelper = (function ($) {
    function getAntiForgeryToken($scope) {
        if ($scope && $scope.length) {
            const scopedToken = $scope.find('input[name="__RequestVerificationToken"]').val();
            if (scopedToken) return scopedToken;
        }
        return $('input[name="__RequestVerificationToken"]').first().val() || '';
    }

    function post(url, data, options) {
        const opts = options || {};
        const headers = Object.assign(
            {
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': getAntiForgeryToken(opts.$scope)
            },
            opts.headers || {}
        );

        return $.ajax({
            url: url,
            method: 'POST',
            data: data || {},
            dataType: 'json',
            cache: false,
            headers: headers
        });
    }

    function postJson(url, payload, options) {
        const opts = options || {};
        const headers = Object.assign(
            {
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': getAntiForgeryToken(opts.$scope)
            },
            opts.headers || {}
        );

        return $.ajax({
            url: url,
            method: 'POST',
            contentType: 'application/json; charset=utf-8',
            data: JSON.stringify(payload || {}),
            dataType: 'json',
            cache: false,
            headers: headers
        });
    }

    function postForm(url, formData, options) {
        const opts = options || {};
        const headers = Object.assign(
            {
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': getAntiForgeryToken(opts.$scope)
            },
            opts.headers || {}
        );

        return $.ajax({
            url: url,
            method: 'POST',
            data: formData,
            processData: false,
            contentType: false,
            dataType: 'json',
            cache: false,
            headers: headers
        });
    }

    function notify(message, isSuccess, containerSelector) {
        const $container = $(containerSelector || '#toastContainer');
        if (!$container.length) return;

        const $toast = $('<div>', {
            class: 'approvals-toast ' + (isSuccess ? 'toast-success' : 'toast-error'),
            text: message
        });

        $container.append($toast);
        setTimeout(() => $toast.remove(), 4000);
    }

    function poll(fn, intervalMs) {
        const delay = Math.max(3000, parseInt(intervalMs, 10) || 15000);
        let timer = null;

        function start() {
            stop();
            timer = setInterval(fn, delay);
        }

        function stop() {
            if (timer) {
                clearInterval(timer);
                timer = null;
            }
        }

        start();
        return { start: start, stop: stop };
    }

    return {
        post: post,
        postJson: postJson,
        postForm: postForm,
        notify: notify,
        poll: poll
    };
})(jQuery);
