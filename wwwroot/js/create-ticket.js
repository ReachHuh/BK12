$(function () {
    const $app = $('#createTicketApp');
    if (!$app.length || !window.AjaxHelper) return;

    const $script = $('script[src*="create-ticket.js"]').last();
    const urls = {
        list: $script.attr('data-list-url') || $app.attr('data-list-url'),
        refund: $script.attr('data-refund-inactive-url'),
        receipt: $script.attr('data-receipt-ticket-url'),
        lookup: $script.attr('data-lookup-ref-url'),
        assign: $script.attr('data-assign-ref-url')
    };

    const state = { page: 1, pageSize: 10, search: '', status: 'all', totalPages: 1, request: 0 };
    let pendingRefMatch = null;
    let searchTimer = null;

    function escapeHtml(value) {
        return $('<div>').text(value == null ? '' : String(value)).html();
    }

    function notify(message, success) {
        AjaxHelper.notify(message, success, '#toastContainer');
    }

    function setTableMessage(message, icon = 'bi-inbox') {
        $('#createTicketTxBody').html(
            `<tr><td colspan="7" class="ticket-table-message"><i class="bi ${icon} me-2" aria-hidden="true"></i>${escapeHtml(message)}</td></tr>`
        );
    }

    function statusBadge(status) {
        const clean = String(status || 'Unknown');
        const paid = clean.toLowerCase() === 'paid';
        return `<span class="tx-status ${paid ? 'tx-status-paid' : 'tx-status-refunded'}">${escapeHtml(clean)}</span>`;
    }

    function renderRow(tx) {
        const inactive = Number(tx.matchInactive) === 1;
        const refunded = String(tx.status || '').toLowerCase() === 'refunded';
        const refundButton = inactive && !refunded
            ? `<button type="button" class="btn btn-sm btn-ticket-refund js-refund-inactive-match" data-match-id="${Number(tx.matchId)}" data-sale-id="${Number(tx.saleId)}"><i class="bi bi-arrow-counterclockwise me-1" aria-hidden="true"></i>Refund</button>`
            : '<span class="text-white-50 small">—</span>';

        return `<tr data-sale-id="${Number(tx.saleId)}" data-match-id="${Number(tx.matchId)}" data-receipt-id="${escapeHtml(tx.receiptId)}">
            <td class="tx-receipt"><span class="d-block">#${Number(tx.saleId)}</span><span class="small text-white-50 js-receipt-id">${escapeHtml(tx.receiptId || 'No receipt')}</span></td>
            <td><span class="fw-semibold d-block">${escapeHtml(tx.customer || 'Unknown')}</span><span class="small text-white-50">${escapeHtml(tx.userId)}</span></td>
            <td><span class="d-block">Match #${Number(tx.matchId)}</span><span class="badge ${inactive ? 'bg-danger' : 'bg-secondary'}">${inactive ? 'Inactive' : 'Active'}</span></td>
            <td>${statusBadge(tx.status)}</td>
            <td class="js-ticket-count">${Number(tx.ticketCount) || 0}</td>
            <td class="tx-amount">$${Number(tx.amount || 0).toFixed(2)}</td>
            <td class="text-end">${refundButton}</td>
        </tr>`;
    }

    function renderPagination(page, totalPages) {
        const $pager = $('#ticketSalesPagination').empty();
        if (totalPages <= 1) return;

        const addButton = (label, target, disabled, active, ariaLabel) => {
            const $button = $('<button>', {
                type: 'button',
                class: `ticket-page-btn${active ? ' active' : ''}${disabled ? ' disabled' : ''}`,
                text: label,
                'aria-label': ariaLabel || `Page ${label}`
            }).attr('data-page', target).prop('disabled', disabled);
            if (active) $button.attr('aria-current', 'page');
            $pager.append($button);
        };

        addButton('‹', Math.max(1, page - 1), page === 1, false, 'Previous page');
        let start = Math.max(1, page - 2);
        let end = Math.min(totalPages, start + 4);
        start = Math.max(1, end - 4);
        if (start > 1) {
            addButton('1', 1, false, false);
            if (start > 2) $pager.append('<span class="ticket-page-ellipsis" aria-hidden="true">…</span>');
        }
        for (let number = start; number <= end; number++) addButton(String(number), number, false, number === page);
        if (end < totalPages) {
            if (end < totalPages - 1) $pager.append('<span class="ticket-page-ellipsis" aria-hidden="true">…</span>');
            addButton(String(totalPages), totalPages, false, false);
        }
        addButton('›', Math.min(totalPages, page + 1), page === totalPages, false, 'Next page');
    }

    function updateSummary(summary) {
        $('#ticketMetricSales').text(Number(summary.totalSales || 0).toLocaleString());
        $('#ticketMetricPaid').text(Number(summary.paidSales || 0).toLocaleString());
        $('#ticketMetricIssued').text(Number(summary.ticketsIssued || 0).toLocaleString());
        $('#ticketMetricRefunded').text(Number(summary.refundedSales || 0).toLocaleString());
    }

    async function loadTransactions() {
        const requestId = ++state.request;
        const $table = $('#createTicketTxTable').addClass('ticket-table-loading');
        $('#ticketSalesCount').text('Loading transactions…');
        try {
            const result = await AjaxHelper.postJson(urls.list, {
                page: state.page,
                pageSize: state.pageSize,
                search: state.search,
                status: state.status
            }, { $scope: $app });
            if (requestId !== state.request) return;
            if (!result || !result.success) throw new Error(result?.message || 'Could not load sales.');

            state.page = result.page || 1;
            state.totalPages = result.totalPages || 1;
            updateSummary(result.summary || {});

            const items = Array.isArray(result.items) ? result.items : [];
            if (items.length) {
                $('#createTicketTxBody').html(items.map(renderRow).join(''));
            } else {
                setTableMessage(state.search || state.status !== 'all' ? 'No sales match these filters.' : 'No sales found.');
            }

            const first = result.totalItems === 0 ? 0 : ((state.page - 1) * state.pageSize) + 1;
            const last = Math.min(state.page * state.pageSize, result.totalItems || 0);
            $('#ticketSalesCount').text(`Showing ${first}–${last} of ${(result.totalItems || 0).toLocaleString()} sales`);
            renderPagination(state.page, state.totalPages);
        } catch (error) {
            if (requestId !== state.request) return;
            setTableMessage(error?.responseJSON?.message || error.message || 'Could not load sales. Try refreshing.', 'bi-exclamation-circle');
            $('#ticketSalesCount').text('Sales could not be loaded');
            $('#ticketSalesPagination').empty();
            notify(error?.responseJSON?.message || 'Could not load ticket sales.', false);
        } finally {
            if (requestId === state.request) $table.removeClass('ticket-table-loading');
        }
    }

    function clearRefPreview() {
        pendingRefMatch = null;
        $('#externalRefPreviewCard').addClass('d-none');
        $('#previewSummaryText').empty();
        $('#previewTicketBadge').attr('class', 'badge').text('');
    }

    $('#btnSearchExternalRef').on('click', async function () {
        const externalRef = $.trim($('#externalRefSearchInput').val() || '');
        if (!externalRef) {
            notify('Enter an externalRef to search.', false);
            $('#externalRefSearchInput').trigger('focus');
            return;
        }

        const $button = $(this).prop('disabled', true).addClass('is-loading');
        clearRefPreview();
        try {
            const result = await AjaxHelper.postJson(urls.lookup, { externalRef }, { $scope: $app });
            if (!result || !result.success || !result.found) {
                notify(result?.message || 'No matching sale found for that externalRef.', false);
                return;
            }

            pendingRefMatch = result;
            const hasTicket = Boolean(result.hasExistingTicket);
            $('#previewSummaryText').text(`Sale #${result.saleId} · ${result.customerName || 'Customer'} · Match #${result.matchId} · $${result.amount}`);
            $('#previewTicketBadge')
                .addClass(hasTicket ? 'bg-success' : 'bg-warning text-dark')
                .text(hasTicket ? 'Ticket exists' : 'Ticket missing');
            $('#btnConfirmAssignRef').prop('disabled', hasTicket);
            $('#externalRefPreviewCard').removeClass('d-none');
        } catch (error) {
            notify(error?.responseJSON?.message || 'Error searching externalRef.', false);
        } finally {
            $button.prop('disabled', false).removeClass('is-loading');
        }
    });

    $('#externalRefSearchInput').on('keydown', function (event) {
        if (event.key === 'Enter') {
            event.preventDefault();
            $('#btnSearchExternalRef').trigger('click');
        }
    });

    $('#btnCancelAssignRef').on('click', clearRefPreview);

    $('#btnConfirmAssignRef').on('click', async function () {
        if (!pendingRefMatch || pendingRefMatch.hasExistingTicket) return;
        const $button = $(this).prop('disabled', true);
        try {
            const result = await AjaxHelper.postJson(urls.assign, {
                externalRef: pendingRefMatch.externalRef,
                saleId: pendingRefMatch.saleId,
                userId: pendingRefMatch.userId
            }, { $scope: $app });
            notify(result.message || 'Ticket assignment processed.', Boolean(result && result.success));
            if (result && result.success) {
                clearRefPreview();
                await loadTransactions();
            } else {
                $button.prop('disabled', false);
            }
        } catch (error) {
            notify(error?.responseJSON?.message || 'Failed to assign ticket.', false);
            $button.prop('disabled', false);
        }
    });

    $('#btnCreateTicketByReceipt').on('click', async function () {
        const receiptId = $.trim($('#receiptIdTicketInput').val() || '');
        if (!receiptId) {
            notify('Enter a Receipt ID.', false);
            $('#receiptIdTicketInput').trigger('focus');
            return;
        }

        const $button = $(this).prop('disabled', true).addClass('is-loading');
        try {
            const result = await AjaxHelper.postJson(urls.receipt, { receiptId }, { $scope: $app });
            notify(result.message || 'Receipt processed.', Boolean(result && result.success));
            if (result && result.success) {
                $('#receiptIdTicketInput').val('');
                await loadTransactions();
            }
        } catch (error) {
            notify(error?.responseJSON?.message || 'Failed to issue ticket from receipt.', false);
        } finally {
            $button.prop('disabled', false).removeClass('is-loading');
        }
    });

    $('#receiptIdTicketInput').on('keydown', function (event) {
        if (event.key === 'Enter') {
            event.preventDefault();
            $('#btnCreateTicketByReceipt').trigger('click');
        }
    });

    $app.on('click', '.js-refund-inactive-match', async function () {
        const $button = $(this);
        const matchId = Number($button.attr('data-match-id'));
        if (!matchId || !window.confirm(`Refund eligible sales for inactive Match #${matchId}?`)) return;

        $button.prop('disabled', true);
        try {
            const result = await AjaxHelper.postJson(urls.refund, { matchId }, { $scope: $app });
            notify(result.message || 'Refund status updated.', Boolean(result && result.success));
            if (result && result.success) await loadTransactions();
            else $button.prop('disabled', false);
        } catch (error) {
            notify(error?.responseJSON?.message || 'Could not update refund status.', false);
            $button.prop('disabled', false);
        }
    });

    $('#ticketSalesSearch').on('input', function () {
        clearTimeout(searchTimer);
        const value = $(this).val();
        searchTimer = setTimeout(() => {
            state.search = String(value || '').trim();
            state.page = 1;
            loadTransactions();
        }, 250);
    });

    $('#ticketStatusFilter').on('change', function () {
        state.status = $(this).val() || 'all';
        state.page = 1;
        loadTransactions();
    });

    $('#ticketPageSize').on('change', function () {
        state.pageSize = Number($(this).val()) || 10;
        state.page = 1;
        loadTransactions();
    });

    $('#ticketSalesPagination').on('click', '[data-page]', function () {
        if (this.disabled) return;
        state.page = Number($(this).attr('data-page')) || 1;
        loadTransactions();
    });

    $('#refreshTicketSalesBtn').on('click', function () {
        state.page = 1;
        loadTransactions();
    });

    $(document).on('keydown', function (event) {
        if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey) return;
        const target = event.target;
        if (target && /INPUT|TEXTAREA|SELECT/.test(target.tagName)) return;
        event.preventDefault();
        $('#ticketSalesSearch').trigger('focus');
    });

    loadTransactions();
});
