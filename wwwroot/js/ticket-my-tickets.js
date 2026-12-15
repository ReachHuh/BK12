(function ($) {
    'use strict';

    $(function () {
        const $filter = $('#ticketFilter');
        const $ticketItems = $('.ticket-item');
        const $ticketCount = $('#ticketCount');
        const $emptyMessage = $('#noTicketsMessage');

        function filterTickets() {
            const selectedStatus = $filter.val() || 'all';
            let visibleCount = 0;

            $ticketItems.each(function () {
                const isVisible = selectedStatus === 'all' || $(this).data('ticketStatus') === selectedStatus;
                $(this).toggle(isVisible);
                if (isVisible) visibleCount++;
            });

            const statusLabels = {
                all: 'tickets',
                valid: 'valid tickets',
                used: 'used tickets'
            };
            $ticketCount.text(`Showing ${visibleCount} ${statusLabels[selectedStatus] || 'tickets'}`);
            $emptyMessage.toggleClass('d-none', visibleCount !== 0);
        }

        if ($filter.length) {
            $filter.on('change', filterTickets);
            filterTickets();
        }

        const $qrModal = $('#ticketQrModal');
        if (!$qrModal.length) return;

        $qrModal.on('show.bs.modal', function (event) {
            const $button = $(event.relatedTarget);
            if (!$button.length) return;

            $('#modalQrImage').attr('src', $button.data('qr') || '');
            $('#modalZone').text(`Zone ${$button.data('zone') || ''}`);
            $('#modalMatch').text(`${$button.data('home') || ''} VS ${$button.data('away') || ''}`);
            $('#modalSchedule').text($button.data('schedule') || '');
            $('#modalStadium').text($button.data('stadium') || '');
            $('#modalTicketId').text(`Ticket ID: ${$button.data('ticketId') || ''}`);
        });

        $qrModal.on('hidden.bs.modal', function () {
            $('#modalQrImage').attr('src', '');
        });
    });
})(jQuery);
