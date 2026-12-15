(function ($) {
    const $bookingForm = $('#bookingForm');
    if (!$bookingForm.length) return;

    const verifyPaymentUrl = $bookingForm.data('verifyUrl');
    const mapUrl = ($('#mapModal').data('mapUrl') || '').trim();
    const rawPriceA = parseFloat($bookingForm.attr('data-zone-a-price'));
    const rawPriceB = parseFloat($bookingForm.attr('data-zone-b-price'));
    const zoneAPrice = Number.isFinite(rawPriceA) ? rawPriceA : 0.01;
    const zoneBPrice = Number.isFinite(rawPriceB) ? rawPriceB : 0.25;

    let activeSaleId = 0;
    let paymentCompleted = false;
    let khqrCountdownId = null;
    let paymentInterval = null;
    let paymentTimeout = null;
    let checkingPayment = false;
    let currentBookingResult = null;
    let currentReceipt = null;
    let showingGroupView = true;

    const modalInstance = (id) => bootstrap.Modal.getOrCreateInstance($('#' + id)[0]);
    const pad2 = (n) => (n < 10 ? '0' + n : '' + n);
    const fmtMoney = (n) => {
        const val = Number(n);
        return (Number.isFinite(val) ? val : 0).toFixed(2);
    };

    function showBookingError(msg) {
        const $err = $('#bookingError');
        if ($err.length) {
            $err.text(msg).removeClass('d-none');
        } else {
            alert(msg);
        }
    }

    function recalculatePrice() {
        const qtyA = parseInt($('#zoneAInput').val(), 10) || 0;
        const qtyB = parseInt($('#zoneBInput').val(), 10) || 0;
        const subA = qtyA * zoneAPrice;
        const subB = qtyB * zoneBPrice;
        const totalQty = qtyA + qtyB;
        const totalPrice = subA + subB;

        $('#calcZoneAQty').text(qtyA);
        $('#calcZoneBQty').text(qtyB);
        $('#calcZoneASubtotal').text(`$${fmtMoney(subA)}`);
        $('#calcZoneBSubtotal').text(`$${fmtMoney(subB)}`);
        $('#calcTotalQty').text(totalQty);
        $('#calcTotalPrice').text(`$${fmtMoney(totalPrice)}`);
    }

    window.updateCount = function (zone, change) {
        if (zone !== 'zoneA' && zone !== 'zoneB') return;

        // Prevent changing quantities while a pending KHQR is waiting for payment
        if (!$('#khqrInlinePanel').hasClass('d-none') && !paymentCompleted) {
            showBookingError('Click "Change Qty" to cancel the current KHQR before changing ticket count.');
            return;
        }

        const $input = $('#' + zone + 'Input');
        const $count = $('#' + zone + 'Count');
        const otherInputId = zone === 'zoneA' ? '#zoneBInput' : '#zoneAInput';

        const currentVal = parseInt($input.val(), 10) || 0;
        const otherVal = parseInt($(otherInputId).val(), 10) || 0;
        const newVal = currentVal + Number(change || 0);

        if (newVal < 0) {
            $count.text(pad2(0));
            $input.val(0);
            recalculatePrice();
            return;
        }

        if (newVal + otherVal > 20) {
            showBookingError('Maximum 20 tickets allowed per transaction.');
            return;
        }

        $('#bookingError').addClass('d-none');
        $count.text(pad2(newVal));
        $input.val(newVal);
        recalculatePrice();
    };

    function stopPaymentChecking() {
        clearInterval(paymentInterval);
        clearTimeout(paymentTimeout);
        paymentInterval = null;
        paymentTimeout = null;
    }

    function resetToButton() {
        stopPaymentChecking();
        clearInterval(khqrCountdownId);
        activeSaleId = 0;
        paymentCompleted = false;
        currentBookingResult = null;
        currentReceipt = null;

        $('#khqrInlinePanel').addClass('d-none');
        $('#checkoutActionArea').removeClass('d-none');
        $('#khqrPaidSuccessView, #btnViewTickets, #btnDownloadReceipt, #khqrError').addClass('d-none');
        $('#khqrPendingView').removeClass('d-none');
    }

    function startKhqrCountdown(expiresAtIso) {
        clearInterval(khqrCountdownId);
        const $timer = $('#khqrTimerText');
        const $verifyBtn = $('#btnVerifyPayment');
        const targetMs = new Date(expiresAtIso).getTime();

        $verifyBtn.prop('disabled', false);

        const tick = () => {
            const diffSec = Math.max(0, Math.floor((targetMs - Date.now()) / 1000));
            const mins = Math.floor(diffSec / 60);
            const secs = diffSec % 60;

            if (diffSec > 0) {
                $timer.attr('class', 'small fw-semibold mt-1')
                    .css('color', '#E1232E')
                    .text(`Expires in ${mins}:${pad2(secs)}`);
            } else {
                $timer.attr('class', 'text-danger small fw-bold mt-1').text('KHQR expired.');
                $verifyBtn.prop('disabled', true);
                stopPaymentChecking();
                clearInterval(khqrCountdownId);
            }
        };

        tick();
        khqrCountdownId = setInterval(tick, 1000);
    }

    function startPaymentChecking(saleId) {
        stopPaymentChecking();
        if (paymentCompleted) return;

        checkPayment(saleId);
        paymentInterval = setInterval(() => {
            if (!paymentCompleted) checkPayment(saleId);
        }, 5000);

        paymentTimeout = setTimeout(() => {
            stopPaymentChecking();
            if (!paymentCompleted) {
                $('#khqrPollStatus').html('Auto-check paused. Click <strong>Check Now</strong> to verify.');
            }
        }, 3 * 60 * 1000);
    }

    function normalizeTicketResult(result) {
        const tickets = Array.isArray(result.tickets) ? result.tickets : [];
        const zoneA = Number(result.zoneA ?? tickets.filter(t => t.zone === 'A').length ?? 0);
        const zoneB = Number(result.zoneB ?? tickets.filter(t => t.zone === 'B').length ?? 0);
        const totalTickets = Number(result.totalTickets ?? (tickets.length || (zoneA + zoneB)));
        const isGroup = typeof result.isGroup === 'boolean' ? result.isGroup : totalTickets > 1;
        const unitPriceA = Number.isFinite(Number(result.zoneAPrice)) ? Number(result.zoneAPrice) : zoneAPrice;
        const unitPriceB = Number.isFinite(Number(result.zoneBPrice)) ? Number(result.zoneBPrice) : zoneBPrice;
        const amount = Number.isFinite(Number(result.amount)) ? Number(result.amount) : (zoneA * unitPriceA + zoneB * unitPriceB);

        return { ...result, zoneA, zoneB, totalTickets, isGroup, tickets, unitPriceA, unitPriceB, amount };
    }

    function renderQrModalContent() {
        if (!currentBookingResult) return;

        const $container = $('#qrTicketsContainer');
        const $dialog = $('#qrModalDialog');
        const $toggleWrapper = $('#qrModeToggleWrapper');
        const $toggleBtn = $('#btnToggleQrMode');
        const { isGroup, tickets, zoneA, zoneB, totalTickets, groupQrImage, groupUid, unitPriceA, unitPriceB, amount } = currentBookingResult;

        $toggleWrapper.toggleClass('d-none', !(isGroup && tickets.length > 0));

        if (isGroup && showingGroupView && groupQrImage) {
            $dialog.removeClass('modal-lg');
            $toggleBtn.html('<i class="bi bi-grid-fill me-1"></i> Switch to Individual Tickets');

            const badges = [
                zoneA > 0 ? `<span class="badge bg-warning text-dark fw-bold px-3 py-2 me-2">Zone A &times; ${zoneA} ($${fmtMoney(unitPriceA)})</span>` : '',
                zoneB > 0 ? `<span class="badge bg-info text-dark fw-bold px-3 py-2">Zone B &times; ${zoneB} ($${fmtMoney(unitPriceB)})</span>` : ''
            ].join('');

            $container.html(`
                <div class="p-4 mx-auto" style="background-color: #04071C; border: 1px solid #E3A649; border-radius: 16px; max-width: 340px;">
                    <div class="text-uppercase fw-bold text-warning small mb-2" style="letter-spacing: 1.5px;">
                        Group Pass &bull; Scan All (${totalTickets})
                    </div>
                    <div class="fw-bold text-white fs-5 mb-2">$${fmtMoney(amount)} USD</div>
                    <div class="mb-3">${badges}</div>
                    <div class="bg-white p-3 rounded-4 d-inline-block my-2 shadow">
                        <img src="${groupQrImage}" alt="Group Ticket QR" style="width: 200px; height: 200px; display: block;" />
                    </div>
                    <div class="text-white-50 mt-3" style="font-size: 0.7rem; word-break: break-all;">
                        Group ID: ${groupUid || ''}
                    </div>
                </div>`);
            return;
        }

        const multi = tickets.length > 1;
        const single = tickets.length === 1;
        const qrSize = single ? '190px' : '140px';
        const colClass = single ? 'col-12' : 'col-sm-6 col-md-4';

        $dialog.toggleClass('modal-lg', multi);
        if (multi) {
            $toggleBtn.html('<i class="bi bi-qr-code-scan me-1"></i> Switch to Group Pass (Scan All)');
        }

        const cards = tickets.map((ticket, index) => {
            const isZoneA = ticket.zone === 'A';
            const badgeClass = isZoneA ? 'bg-warning text-dark' : 'bg-info text-dark';
            const ticketPrice = Number.isFinite(Number(ticket.price)) ? Number(ticket.price) : (isZoneA ? unitPriceA : unitPriceB);
            return `
                <div class="${colClass}">
                    <div class="p-3 text-center h-100 mx-auto" style="background-color: #04071C; border: 1px solid #E3A649; border-radius: 14px; max-width: 320px;">
                        <div class="d-flex justify-content-center align-items-center gap-2 mb-2">
                            <span class="badge ${badgeClass} fw-bold">ZONE ${ticket.zone}</span>
                            <span class="badge bg-dark border border-warning text-warning fw-bold">$${fmtMoney(ticketPrice)}</span>
                        </div>
                        <div class="bg-white p-2 rounded-3 d-inline-block my-2 shadow">
                            <img src="${ticket.qrImage}" alt="Ticket QR" style="width: ${qrSize}; height: ${qrSize}; display: block;" />
                        </div>
                        <div class="text-white fw-bold small mt-1">Ticket #${index + 1}</div>
                        <div class="text-white-50 text-truncate" style="font-size: 0.65rem;" title="${ticket.uid}">${ticket.uid}</div>
                    </div>
                </div>`;
        }).join('');

        $container.html(`<div class="row g-3 justify-content-center">${cards}</div>`);
    }

    function openTicketPassModal() {
        if (!currentBookingResult) return;
        renderQrModalContent();
        modalInstance('qrTicketModal').show();
    }

    function showPaidSuccess(result) {
        if (paymentCompleted) return;
        paymentCompleted = true;

        stopPaymentChecking();
        clearInterval(khqrCountdownId);

        $('#khqrPendingView, #khqrError, #btnVerifyPayment').addClass('d-none');
        $('#khqrPaidSuccessView, #btnViewTickets, #btnDownloadReceipt').removeClass('d-none');
        $('#btnResetKhqr').text('New Booking');

        if (result?.message) $('#khqrPaidMessage').text(result.message);

        $('#zoneACount, #zoneBCount').text('00');
        $('#zoneAInput, #zoneBInput').val('0');
        recalculatePrice();

        currentBookingResult = normalizeTicketResult(result || {});
        currentReceipt = result?.receipt || result || {};
        showingGroupView = currentBookingResult.isGroup;
        renderQrModalContent();
    }

    function downloadReceipt() {
        if (!currentReceipt || !currentBookingResult) return;

        const receiptId = currentReceipt.receiptId || `SALE-${currentReceipt.saleId || activeSaleId}`;
        const paidAt = currentReceipt.paidAtUtc
            ? new Date(currentReceipt.paidAtUtc).toLocaleString()
            : new Date().toLocaleString();
        const lines = [
            'BK12 TICKET PAYMENT RECEIPT',
            '========================================',
            `Receipt ID: ${receiptId}`,
            `Sale ID: ${currentReceipt.saleId || activeSaleId}`,
            `Payment status: PAID`,
            `Paid at: ${paidAt}`,
            `Match ID: ${currentReceipt.matchId || 'Unavailable'}`,
            `Zone A tickets: ${currentBookingResult.zoneA}`,
            `Zone B tickets: ${currentBookingResult.zoneB}`,
            `Order total: $${fmtMoney(currentReceipt.orderAmount ?? currentBookingResult.amount)} ${currentReceipt.currency || 'USD'}`,
            `Amount paid: $${fmtMoney(currentReceipt.paidAmount ?? currentReceipt.orderAmount ?? currentBookingResult.amount)} ${currentReceipt.currency || 'USD'}`,
            `Bakong transaction reference: ${currentReceipt.transactionHash || 'Unavailable'}`,
            '',
            'Keep this receipt and transaction reference when contacting BK12 support.'
        ];
        const blob = new Blob([lines.join('\r\n')], { type: 'text/plain;charset=utf-8' });
        const downloadUrl = URL.createObjectURL(blob);
        const $downloadLink = $('<a>', {
            href: downloadUrl,
            download: `BK12-Receipt-${receiptId}.txt`
        }).appendTo('body');

        $downloadLink[0].click();
        $downloadLink.remove();
        window.setTimeout(() => URL.revokeObjectURL(downloadUrl), 1000);
    }

    async function checkPayment(saleId) {
        if (checkingPayment || paymentCompleted || !saleId) return;

        checkingPayment = true;
        const $err = $('#khqrError');
        const $status = $('#khqrPollStatus');
        const $verifyBtn = $('#btnVerifyPayment');
        const prevHtml = $verifyBtn.html();

        $verifyBtn.prop('disabled', true).html('<span class="spinner-border spinner-border-sm me-1"></span> Checking...');

        try {
            const token = $bookingForm.find('input[name="__RequestVerificationToken"]').val();
            const payload = { saleId };
            if (token) payload.__RequestVerificationToken = token;

            const result = await $.ajax({
                url: verifyPaymentUrl,
                method: 'POST',
                data: payload
            });

            if (result && (result.status === 'Paid' || result.success === true)) {
                showPaidSuccess(result);
            } else if (result?.status === 'Expired') {
                stopPaymentChecking();
                clearInterval(khqrCountdownId);
                $err.text(result.message || 'This booking has expired.').removeClass('d-none');
            } else if (result?.status === 'Error') {
                $err.text(result.message || 'Unable to verify payment.').removeClass('d-none');
            } else {
                $err.addClass('d-none');
                if (result?.message) {
                    $status.html(`<span class="spinner-border spinner-border-sm text-warning me-1"></span> ${result.message}`);
                }
            }
        } catch (err) {
            console.error('Verify payment error:', err);
            $err.text(err?.responseJSON?.message || 'Unable to check payment.').removeClass('d-none');
        } finally {
            checkingPayment = false;
            if (!paymentCompleted) $verifyBtn.prop('disabled', false).html(prevHtml);
        }
    }

    $('#btnToggleQrMode').on('click', () => {
        showingGroupView = !showingGroupView;
        renderQrModalContent();
    });

    $('#btnViewTickets').on('click', openTicketPassModal);
    $('#btnDownloadReceipt').on('click', downloadReceipt);
    $('#btnVerifyPayment').on('click', () => checkPayment(activeSaleId));
    $('#btnResetKhqr').on('click', resetToButton);

    $bookingForm.on('submit', async function (e) {
        e.preventDefault();

        const qtyA = parseInt($('#zoneAInput').val(), 10) || 0;
        const qtyB = parseInt($('#zoneBInput').val(), 10) || 0;
        $('#bookingError').addClass('d-none');

        if (qtyA + qtyB <= 0 || qtyA + qtyB > 20) {
            showBookingError('Select between 1 and 20 tickets.');
            return;
        }

        const $submitBtn = $('#btnContinue').prop('disabled', true).text('Generating KHQR...');

        try {
            const result = await $.ajax({
                url: this.action,
                method: 'POST',
                data: new FormData(this),
                processData: false,
                contentType: false
            });

            if (!result || !result.success) {
                showBookingError((result && result.message) || 'Unable to generate KHQR.');
                return;
            }

            activeSaleId = result.saleId ?? result.sale_ID ?? result.Sale_ID ?? 0;
            paymentCompleted = false;
            currentBookingResult = null;

            $('#checkoutActionArea').addClass('d-none');
            $('#khqrInlinePanel').removeClass('d-none');
            $('#khqrPendingView, #btnVerifyPayment').removeClass('d-none');
            $('#khqrPaidSuccessView, #btnViewTickets, #khqrError').addClass('d-none');
            $('#btnResetKhqr').text('Change Qty');
            $('#khqrPollStatus').html('<span class="spinner-border spinner-border-sm text-warning me-1"></span> Checking payment status...');
            $('#receiptSaleRef').text(activeSaleId ? `Sale #${activeSaleId}` : 'Receipt');

            const lines = [
                result.zoneA > 0 ? `<div class="receipt-row"><span class="text-white-50">Zone A &times; ${result.zoneA}</span><span class="text-white">@ $${fmtMoney(result.zoneAPrice ?? zoneAPrice)}</span></div>` : '',
                result.zoneB > 0 ? `<div class="receipt-row"><span class="text-white-50">Zone B &times; ${result.zoneB}</span><span class="text-white">@ $${fmtMoney(result.zoneBPrice ?? zoneBPrice)}</span></div>` : ''
            ].join('');

            const computedTotal = result.amount ?? (qtyA * zoneAPrice + qtyB * zoneBPrice);
            $('#receiptLineItems').html(lines);
            $('#receiptTotal').text(fmtMoney(computedTotal));
            $('#khqrQrImage').attr('src', result.qrImage);

            if (result.expiresAt) startKhqrCountdown(result.expiresAt);
            startPaymentChecking(activeSaleId);
        } catch (err) {
            console.error('Initiate KHQR error:', err);
            showBookingError(err?.responseJSON?.message || 'Something went wrong while generating KHQR.');
        } finally {
            $submitBtn.prop('disabled', false).text('Generate KHQR');
        }
    });

    $('#mapModal').on('show.bs.modal', () => {
        const $container = $('#mapFrameContainer');
        if (!mapUrl) {
            $container.html(`
                <div class="d-flex flex-column align-items-center justify-content-center h-100 gap-3">
                    <i class="bi bi-map text-warning" style="font-size: 48px;"></i>
                    <div class="fw-semibold">Map Unavailable</div>
                    <div class="text-white-50 small">Location information has not been provided.</div>
                </div>`);
        } else {
            $container.html(mapUrl.toLowerCase().includes('<iframe')
                ? mapUrl
                : `<iframe src="${mapUrl}" allowfullscreen="" loading="lazy" referrerpolicy="strict-origin-when-cross-origin"></iframe>`);
        }
    }).on('hidden.bs.modal', () => {
        $('#mapFrameContainer').empty();
    });

    recalculatePrice();
})(jQuery);

// page 2 ticket scanner
$(function () {
    const $reader = $('#reader');
    if (!$reader.length) return;

    const { verifyUrl, commitUrl } = $reader.data();
    const html5QrCode = new Html5Qrcode('reader');
    const config = { fps: 10, qrbox: { width: 250, height: 250 } };
    const confirmModalInstance = new bootstrap.Modal($('#scanConfirmModal')[0]);

    let isProcessing = false;
    let isStarting = false;
    let shouldResumeScanner = true;
    let lastScannedCode = null;
    let lastScanTime = 0;
    let pendingScanUid = null;

    const stats = { admitted: 0, rejected: 0, scanned: 0 };
    const icons = {
        info: 'bi-hourglass-split',
        success: 'bi-check-circle-fill',
        error: 'bi-x-circle-fill'
    };

    function updateStats() {
        $('#admittedCount').text(stats.admitted);
        $('#rejectedCount').text(stats.rejected);
        $('#sessionCount').text(stats.scanned);
    }

    function showScanFeedback(type, message) {
        $('#scanResultAlert')
            .removeClass('d-none is-info is-success is-error')
            .addClass('is-' + type);
        $('#feedbackIcon').attr('class', 'bi ' + icons[type]);
        $('#feedbackText').text(message);
    }

    function recordOutcome(ok, message) {
        stats[ok ? 'admitted' : 'rejected']++;
        updateStats();
        showScanFeedback(ok ? 'success' : 'error', message);
    }

    async function sendRequest(url, uid) {
        return $.ajax({
            url,
            method: 'POST',
            data: { scanneduid: uid }
        });
    }

    async function qrCodeSuccessCallback(decodedText) {
        const now = Date.now();
        if (isProcessing || (decodedText === lastScannedCode && now - lastScanTime < 5000)) return;

        isProcessing = true;
        lastScannedCode = decodedText;
        lastScanTime = now;
        stats.scanned++;
        updateStats();
        showScanFeedback('info', 'Checking ticket validity...');

        try {
            const result = await sendRequest(verifyUrl, decodedText);
            if (!result.success) {
                recordOutcome(false, result.message || 'Invalid ticket.');
                isProcessing = false;
                return;
            }

            if (html5QrCode.isScanning) await html5QrCode.pause();
            pendingScanUid = decodedText;
            $('#confirmTicketDetails').text(result.message);
            confirmModalInstance.show();
        } catch (err) {
            console.error('Verification error:', err);
            recordOutcome(false, 'Verification failed: ' + (err.responseJSON?.message || err.statusText || err.message));
            isProcessing = false;
        }
    }

    $('#btnConfirmScan').on('click', async function () {
        if (!pendingScanUid || !isProcessing) return;

        const $btns = $('#btnConfirmScan, #btnCancelScan').prop('disabled', true);
        try {
            const result = await sendRequest(commitUrl, pendingScanUid);
            if (result.success) {
                recordOutcome(true, result.message || 'Ticket admitted successfully.');
                confirmModalInstance.hide();
            } else {
                recordOutcome(false, result.message || 'Ticket admission failed.');
            }
        } catch (err) {
            console.error('Commit error:', err);
            showScanFeedback('error', 'Failed to admit ticket: ' + (err.responseJSON?.message || err.statusText || err.message));
        } finally {
            $btns.prop('disabled', false);
        }
    });

    $('#btnCancelScan').on('click', () => {
        showScanFeedback('info', 'Ticket admission cancelled.');
        confirmModalInstance.hide();
    });

    $('#scanConfirmModal').on('hidden.bs.modal', () => {
        pendingScanUid = null;
        isProcessing = false;
        if (shouldResumeScanner && html5QrCode.isScanning) {
            try { html5QrCode.resume(); } catch (err) { console.error('Scanner resume error:', err); }
        }
    });

    async function startScanner() {
        if (html5QrCode.isScanning || isStarting) return;
        isStarting = true;
        shouldResumeScanner = true;

        try {
            await html5QrCode.start({ facingMode: 'environment' }, config, qrCodeSuccessCallback);
            $('#startScanBtn').addClass('d-none');
            $('#stopScanBtn').removeClass('d-none');
        } catch (err) {
            console.error('Camera error:', err);
            showScanFeedback('error', 'Camera access denied or unavailable.');
            $('#startScanBtn').removeClass('d-none');
            $('#stopScanBtn').addClass('d-none');
        } finally {
            isStarting = false;
        }
    }

    async function stopScanner() {
        shouldResumeScanner = false;
        if (html5QrCode.isScanning) {
            try {
                await html5QrCode.stop();
                $('#stopScanBtn').addClass('d-none');
                $('#startScanBtn').removeClass('d-none');
            } catch (err) {
                console.error('Scanner stop error:', err);
            }
        }
    }

    $('#startScanBtn').on('click', startScanner);
    $('#stopScanBtn').on('click', stopScanner);

    updateStats();
    startScanner();
});
