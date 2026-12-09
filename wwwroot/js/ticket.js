(function () {
    const bookingForm = document.getElementById('bookingForm');
    if (!bookingForm) return;

    const verifyPaymentUrl = bookingForm.dataset.verifyUrl;
    const mapUrl = (document.getElementById('mapModal')?.dataset.mapUrl || '').trim();

    let activeSaleId = 0;
    let paymentCompleted = false;
    let khqrCountdownId = null;
    let paymentInterval = null;
    let paymentTimeout = null;
    let checkingPayment = false;
    let currentBookingResult = null;
    let showingGroupView = true;

    window.updateCount = function (zone, change) {
        const countSpan = document.getElementById(zone + 'Count');
        const inputField = document.getElementById(zone + 'Input');

        const currentVal = parseInt(countSpan.innerText, 10) || 0;
        const newVal = currentVal + change;

        const totalOtherZone = zone === 'zoneA'
            ? (parseInt(document.getElementById('zoneBCount').innerText, 10) || 0)
            : (parseInt(document.getElementById('zoneACount').innerText, 10) || 0);

        if (newVal >= 0 && (newVal + totalOtherZone) <= 20) {
            countSpan.innerText = newVal < 10 ? '0' + newVal : '' + newVal;
            inputField.value = newVal;
        }
    };

    function startKhqrCountdown(expiresAtIso) {
        clearInterval(khqrCountdownId);
        const timerEl = document.getElementById('khqrTimerText');
        const verifyBtn = document.getElementById('btnVerifyPayment');
        const targetMs = new Date(expiresAtIso).getTime();

        if (verifyBtn) verifyBtn.disabled = false;

        function tick() {
            const diffSec = Math.max(0, Math.floor((targetMs - Date.now()) / 1000));
            const mins = Math.floor(diffSec / 60);
            const secs = diffSec % 60;

            if (diffSec > 0) {
                timerEl.className = 'text-warning small fw-semibold mt-1';
                timerEl.innerText = `Expires in ${mins}:${secs < 10 ? '0' : ''}${secs}`;
            } else {
                timerEl.className = 'text-danger small fw-bold mt-1';
                timerEl.innerText = 'KHQR expired.';
                if (verifyBtn) verifyBtn.disabled = true;
                stopPaymentChecking();
                clearInterval(khqrCountdownId);
            }
        }

        tick();
        khqrCountdownId = setInterval(tick, 1000);
    }

    function startPaymentChecking(saleId) {
        stopPaymentChecking();
        if (paymentCompleted) return;

        checkPayment(saleId);

        paymentInterval = setInterval(() => {
            if (!paymentCompleted) {
                checkPayment(saleId);
            }
        }, 5000);

        paymentTimeout = setTimeout(() => {
            stopPaymentChecking();
            const statusEl = document.getElementById('khqrPollStatus');
            if (statusEl && !paymentCompleted) {
                statusEl.innerHTML = 'Auto-check paused. Click <strong>Check Now</strong> to verify.';
            }
        }, 3 * 60 * 1000);
    }

    function stopPaymentChecking() {
        clearInterval(paymentInterval);
        clearTimeout(paymentTimeout);
        paymentInterval = null;
        paymentTimeout = null;
    }

    function normalizeTicketResult(result) {
        const tickets = Array.isArray(result.tickets) ? result.tickets : [];
        const zoneA = Number(result.zoneA ?? tickets.filter(t => t.zone === 'A').length ?? 0);
        const zoneB = Number(result.zoneB ?? tickets.filter(t => t.zone === 'B').length ?? 0);
        const totalTickets = Number(result.totalTickets ?? (tickets.length || (zoneA + zoneB)));
        const isGroup = typeof result.isGroup === 'boolean' ? result.isGroup : totalTickets > 1;

        return {
            ...result,
            zoneA,
            zoneB,
            totalTickets,
            isGroup,
            tickets
        };
    }

    function renderQrModalContent() {
        if (!currentBookingResult) return;

        const container = document.getElementById('qrTicketsContainer');
        const modalDialog = document.getElementById('qrModalDialog');
        const toggleWrapper = document.getElementById('qrModeToggleWrapper');
        const toggleBtn = document.getElementById('btnToggleQrMode');

        if (currentBookingResult.isGroup && currentBookingResult.tickets.length > 0) {
            toggleWrapper.classList.remove('d-none');
        } else {
            toggleWrapper.classList.add('d-none');
        }

        if (currentBookingResult.isGroup && showingGroupView && currentBookingResult.groupQrImage) {
            modalDialog.classList.remove('modal-lg');
            toggleBtn.innerHTML = '<i class="bi bi-grid-fill me-1"></i> Switch to Individual Tickets';

            let zoneBadges = '';
            if (currentBookingResult.zoneA > 0) {
                zoneBadges += `<span class="badge bg-warning text-dark fw-bold px-3 py-2 me-2">Zone A &times; ${currentBookingResult.zoneA}</span>`;
            }
            if (currentBookingResult.zoneB > 0) {
                zoneBadges += `<span class="badge bg-info text-dark fw-bold px-3 py-2">Zone B &times; ${currentBookingResult.zoneB}</span>`;
            }

            container.innerHTML = `
                <div class="p-4 mx-auto" style="background-color: #04071C; border: 1px solid #E3A649; border-radius: 16px; max-width: 340px;">
                    <div class="text-uppercase fw-bold text-warning small mb-2" style="letter-spacing: 1.5px;">
                        Group Pass &bull; Scan All (${currentBookingResult.totalTickets})
                    </div>
                    <div class="mb-3">${zoneBadges}</div>
                    <div class="bg-white p-3 rounded-4 d-inline-block my-2 shadow">
                        <img src="${currentBookingResult.groupQrImage}" alt="Group Ticket QR" style="width: 200px; height: 200px; display: block;" />
                    </div>
                    <div class="text-white-50 mt-3" style="font-size: 0.7rem; word-break: break-all;">
                        Group ID: ${currentBookingResult.groupUid || ''}
                    </div>
                </div>`;
        } else {
            if (currentBookingResult.tickets.length > 1) {
                modalDialog.classList.add('modal-lg');
                toggleBtn.innerHTML = '<i class="bi bi-qr-code-scan me-1"></i> Switch to Group Pass (Scan All)';
            } else {
                modalDialog.classList.remove('modal-lg');
            }

            let cardsHtml = '<div class="row g-3 justify-content-center">';
            currentBookingResult.tickets.forEach((ticket, index) => {
                const badgeClass = ticket.zone === 'A' ? 'bg-warning text-dark' : 'bg-info text-dark';
                cardsHtml += `
                    <div class="${currentBookingResult.tickets.length === 1 ? 'col-12' : 'col-sm-6 col-md-4'}">
                        <div class="p-3 text-center h-100 mx-auto" style="background-color: #04071C; border: 1px solid #E3A649; border-radius: 14px; max-width: 320px;">
                            <span class="badge ${badgeClass} fw-bold mb-2">ZONE ${ticket.zone}</span>
                            <div class="bg-white p-2 rounded-3 d-inline-block my-2 shadow">
                                <img src="${ticket.qrImage}" alt="Ticket QR" style="width: ${currentBookingResult.tickets.length === 1 ? '190px' : '140px'}; height: ${currentBookingResult.tickets.length === 1 ? '190px' : '140px'}; display: block;" />
                            </div>
                            <div class="text-white fw-bold small mt-1">Ticket #${index + 1}</div>
                            <div class="text-white-50 text-truncate" style="font-size: 0.65rem;" title="${ticket.uid}">
                                ${ticket.uid}
                            </div>
                        </div>
                    </div>`;
            });
            cardsHtml += '</div>';
            container.innerHTML = cardsHtml;
        }
    }

    function openTicketPassModal() {
        if (!currentBookingResult) return;
        renderQrModalContent();

        const khqrModalEl = document.getElementById('khqrPaymentModal');
        if (khqrModalEl) {
            bootstrap.Modal.getOrCreateInstance(khqrModalEl).hide();
        }
        bootstrap.Modal.getOrCreateInstance(document.getElementById('qrTicketModal')).show();
    }

    function showPaidSuccess(result) {
        if (paymentCompleted) return;
        paymentCompleted = true;

        stopPaymentChecking();
        clearInterval(khqrCountdownId);

        document.getElementById('khqrPendingView')?.classList.add('d-none');
        document.getElementById('khqrPaidSuccessView')?.classList.remove('d-none');
        document.getElementById('khqrError')?.classList.add('d-none');
        document.getElementById('btnVerifyPayment')?.classList.add('d-none');
        document.getElementById('btnViewTickets')?.classList.remove('d-none');

        const paidMsgEl = document.getElementById('khqrPaidMessage');
        if (paidMsgEl && result?.message) {
            paidMsgEl.innerText = result.message;
        }

        document.getElementById('zoneACount').innerText = '00';
        document.getElementById('zoneAInput').value = '0';
        document.getElementById('zoneBCount').innerText = '00';
        document.getElementById('zoneBInput').value = '0';

        currentBookingResult = normalizeTicketResult(result || {});
        showingGroupView = currentBookingResult.isGroup;
        renderQrModalContent();
    }

    async function checkPayment(saleId) {
        if (checkingPayment || paymentCompleted) return;

        checkingPayment = true;
        const errEl = document.getElementById('khqrError');
        const statusEl = document.getElementById('khqrPollStatus');
        const verifyBtn = document.getElementById('btnVerifyPayment');
        const prevHtml = verifyBtn ? verifyBtn.innerHTML : '';

        if (verifyBtn) {
            verifyBtn.disabled = true;
            verifyBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-1"></span> Checking...';
        }

        try {
            const tokenInput = document.querySelector('#bookingForm input[name="__RequestVerificationToken"]');
            const payload = new URLSearchParams({ saleId: saleId });
            if (tokenInput) {
                payload.append('__RequestVerificationToken', tokenInput.value);
            }

            const response = await fetch(verifyPaymentUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: payload.toString()
            });

            const result = await response.json();

            if (result && (result.status === 'Paid' || result.success === true)) {
                showPaidSuccess(result);
            } else if (result && result.status === 'Expired') {
                stopPaymentChecking();
                clearInterval(khqrCountdownId);
                errEl.innerText = result.message || 'This booking has expired.';
                errEl.classList.remove('d-none');
            } else if (result && result.status === 'Error') {
                errEl.innerText = result.message || 'Unable to verify payment.';
                errEl.classList.remove('d-none');
            } else {
                errEl.classList.add('d-none');
                if (statusEl && result && result.message) {
                    statusEl.innerHTML = `<span class="spinner-border spinner-border-sm text-warning me-1"></span> ${result.message}`;
                }
            }
        } catch (err) {
            errEl.innerText = 'Unable to check payment.';
            errEl.classList.remove('d-none');
        } finally {
            checkingPayment = false;
            if (!paymentCompleted && verifyBtn) {
                verifyBtn.disabled = false;
                verifyBtn.innerHTML = prevHtml;
            }
        }
    }

    document.getElementById('btnToggleQrMode')?.addEventListener('click', function () {
        showingGroupView = !showingGroupView;
        renderQrModalContent();
    });

    document.getElementById('btnViewTickets')?.addEventListener('click', function () {
        openTicketPassModal();
    });

    document.getElementById('btnVerifyPayment')?.addEventListener('click', function () {
        checkPayment(activeSaleId);
    });

    bookingForm.addEventListener('submit', async function (e) {
        e.preventDefault();

        const errorEl = document.getElementById('bookingError');
        const submitBtn = document.getElementById('btnContinue');
        errorEl.classList.add('d-none');

        const formData = new FormData(this);
        submitBtn.disabled = true;
        submitBtn.innerText = 'Preparing Receipt...';

        try {
            const response = await fetch(this.action, {
                method: 'POST',
                body: formData
            });

            const result = await response.json();

            if (!result.success) {
                errorEl.innerText = result.message || 'Unable to generate receipt.';
                errorEl.classList.remove('d-none');
                return;
            }

            activeSaleId = result.saleId ?? result.sale_ID ?? result.Sale_ID ?? 0;
            paymentCompleted = false;
            currentBookingResult = null;

            document.getElementById('khqrPendingView')?.classList.remove('d-none');
            document.getElementById('khqrPaidSuccessView')?.classList.add('d-none');
            document.getElementById('btnVerifyPayment')?.classList.remove('d-none');
            document.getElementById('btnViewTickets')?.classList.add('d-none');
            document.getElementById('khqrError')?.classList.add('d-none');
            document.getElementById('khqrPollStatus').innerHTML =
                '<span class="spinner-border spinner-border-sm text-warning me-1"></span> Checking payment status...';

            document.getElementById('receiptSaleRef').innerText = activeSaleId ? `Sale #${activeSaleId}` : 'Receipt';

            let linesHtml = '';
            if (result.zoneA > 0) {
                linesHtml += `<div class="receipt-row"><span class="text-white-50">Zone A &times; ${result.zoneA}</span><span class="text-white">@ $${result.zoneAPrice ?? ''}</span></div>`;
            }
            if (result.zoneB > 0) {
                linesHtml += `<div class="receipt-row"><span class="text-white-50">Zone B &times; ${result.zoneB}</span><span class="text-white">@ $${result.zoneBPrice ?? ''}</span></div>`;
            }
            document.getElementById('receiptLineItems').innerHTML = linesHtml;
            document.getElementById('receiptTotal').innerText = `$${result.amount}`;
            document.getElementById('khqrQrImage').src = result.qrImage;

            if (result.expiresAt) {
                startKhqrCountdown(result.expiresAt);
            }

            bootstrap.Modal.getOrCreateInstance(document.getElementById('khqrPaymentModal')).show();
            startPaymentChecking(activeSaleId);

        } catch (err) {
            errorEl.innerText = 'Something went wrong while generating KHQR.';
            errorEl.classList.remove('d-none');
        } finally {
            submitBtn.disabled = false;
            submitBtn.innerText = 'Continue Booking';
        }
    });

    document.getElementById('khqrPaymentModal')?.addEventListener('hidden.bs.modal', function () {
        stopPaymentChecking();
        clearInterval(khqrCountdownId);
    });

    document.getElementById('mapModal')?.addEventListener('show.bs.modal', function () {
        const container = document.getElementById('mapFrameContainer');

        if (!mapUrl) {
            container.innerHTML = `
                <div class="d-flex flex-column align-items-center justify-content-center h-100 gap-3">
                    <i class="bi bi-map text-warning" style="font-size: 48px;"></i>
                    <div class="fw-semibold">Map Unavailable</div>
                    <div class="text-white-50 small">Location information has not been provided.</div>
                </div>`;
        } else if (mapUrl.toLowerCase().includes('<iframe')) {
            container.innerHTML = mapUrl;
        } else {
            container.innerHTML = `<iframe src="${mapUrl}" allowfullscreen="" loading="lazy" referrerpolicy="strict-origin-when-cross-origin"></iframe>`;
        }
    });

    document.getElementById('mapModal')?.addEventListener('hidden.bs.modal', function () {
        document.getElementById('mapFrameContainer').innerHTML = '';
    });
})();

// page 2

// page 2
document.addEventListener("DOMContentLoaded", function () {

    const readerEl = document.getElementById('reader');
    if (!readerEl) return;
    const verifyUrl = readerEl.dataset.verifyUrl;
    const commitUrl = readerEl.dataset.commitUrl;

    // ---- state ----
    let html5QrCode;
    let isProcessing = false;
    let isStarting = false;
    let shouldResumeScanner = true;

    let lastScannedCode = null;
    let lastScanTime = 0;

    let pendingScanUid = null;
    let confirmModalInstance = null;

    const stats = {
        admitted: 0,
        rejected: 0,
        scanned: 0
    };

    const alertBox = document.getElementById('scanResultAlert');
    const feedbackIcon = document.getElementById('feedbackIcon');
    const feedbackText = document.getElementById('feedbackText');

    const startBtn = document.getElementById('startScanBtn');
    const stopBtn = document.getElementById('stopScanBtn');

    const confirmBtn = document.getElementById('btnConfirmScan');
    const cancelBtn = document.getElementById('btnCancelScan');

    const confirmDetails = document.getElementById('confirmTicketDetails');
    const confirmModal = document.getElementById('scanConfirmModal');

    confirmModalInstance = new bootstrap.Modal(confirmModal);

    html5QrCode = new Html5Qrcode("reader");

    const config = {
        fps: 10,
        qrbox: { width: 250, height: 250 }
    };

    async function sendRequest(url, uid) {
        const formData = new URLSearchParams();
        formData.append('scanneduid', uid);

        const response = await fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: formData.toString()
        });

        const result = await response.json();

        if (!response.ok) {
            throw new Error(result.message || `HTTP Error: ${response.status}`);
        }

        return result;
    }

    function updateStats() {
        document.getElementById('admittedCount').textContent = stats.admitted;
        document.getElementById('rejectedCount').textContent = stats.rejected;
        document.getElementById('sessionCount').textContent = stats.scanned;
    }

    function showScanFeedback(type, message) {
        alertBox.classList.remove('d-none', 'is-info', 'is-success', 'is-error');
        alertBox.classList.add('is-' + type);

        const icons = {
            info: 'bi-hourglass-split',
            success: 'bi-check-circle-fill',
            error: 'bi-x-circle-fill'
        };

        feedbackIcon.className = 'bi ' + icons[type];
        feedbackText.textContent = message;
    }

    async function qrCodeSuccessCallback(decodedText) {
        const now = Date.now();

        if (isProcessing || (decodedText === lastScannedCode && now - lastScanTime < 5000)) {
            return;
        }

        isProcessing = true;
        lastScannedCode = decodedText;
        lastScanTime = now;

        stats.scanned++;
        updateStats();

        showScanFeedback('info', 'Checking ticket validity...');

        try {
            const result = await sendRequest(verifyUrl, decodedText);

            if (!result.success) {
                stats.rejected++;
                updateStats();
                showScanFeedback('error', result.message || 'Invalid ticket.');
                isProcessing = false;
                return;
            }

            if (html5QrCode.isScanning) {
                await html5QrCode.pause();
            }

            pendingScanUid = decodedText;
            confirmDetails.textContent = result.message;
            confirmModalInstance.show();

        } catch (err) {
            console.error('Verification error:', err);
            stats.rejected++;
            updateStats();
            showScanFeedback('error', 'Verification failed: ' + err.message);
            isProcessing = false;
        }
    }

    confirmBtn.addEventListener('click', async function () {
        if (!pendingScanUid || !isProcessing) return;

        confirmBtn.disabled = true;
        cancelBtn.disabled = true;

        try {
            const result = await sendRequest(commitUrl, pendingScanUid);

            if (result.success) {
                stats.admitted++;
                showScanFeedback('success', result.message || 'Ticket admitted successfully.');
                updateStats();
                confirmModalInstance.hide();
            } else {
                stats.rejected++;
                updateStats();
                showScanFeedback('error', result.message || 'Ticket admission failed.');
            }
        } catch (err) {
            console.error('Commit error:', err);
            showScanFeedback('error', 'Failed to admit ticket: ' + err.message);
        } finally {
            confirmBtn.disabled = false;
            cancelBtn.disabled = false;
        }
    });

    cancelBtn.addEventListener('click', function () {
        showScanFeedback('info', 'Ticket admission cancelled.');
        confirmModalInstance.hide();
    });

    confirmModal.addEventListener('hidden.bs.modal', function () {
        pendingScanUid = null;
        isProcessing = false;

        if (shouldResumeScanner && html5QrCode) {
            try {
                if (html5QrCode.isScanning) {
                    html5QrCode.resume();
                }
            } catch (err) {
                console.error('Scanner resume error:', err);
            }
        }
    });

    async function startScanner() {
        if (html5QrCode.isScanning || isStarting) return;

        isStarting = true;
        shouldResumeScanner = true;

        try {
            await html5QrCode.start(
                { facingMode: 'environment' },
                config,
                qrCodeSuccessCallback
            );

            startBtn.classList.add('d-none');
            stopBtn.classList.remove('d-none');
        } catch (err) {
            console.error('Camera error:', err);
            showScanFeedback('error', 'Camera access denied or unavailable.');
            startBtn.classList.remove('d-none');
            stopBtn.classList.add('d-none');
        } finally {
            isStarting = false;
        }
    }

    async function stopScanner() {
        shouldResumeScanner = false;

        if (html5QrCode && html5QrCode.isScanning) {
            try {
                await html5QrCode.stop();
                stopBtn.classList.add('d-none');
                startBtn.classList.remove('d-none');
            } catch (err) {
                console.error('Scanner stop error:', err);
            }
        }
    }

    startBtn.addEventListener('click', startScanner);
    stopBtn.addEventListener('click', stopScanner);

    updateStats();
    startScanner();
});