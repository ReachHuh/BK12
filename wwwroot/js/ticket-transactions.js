$(function() {

    const initialData = JSON.parse($('#transactionInitialData').text() || '{}');
    const endpointUrl = $('.tx-page').data('endpointUrl');

    function polarToCartesian(cx, cy, r, angleDeg) {
        const rad = ((angleDeg - 90) * Math.PI) / 180;

        return {
            x: cx + r * Math.cos(rad),
            y: cy + r * Math.sin(rad)
        };
    }

    function drawSlice(cx, cy, r, startAngle, endAngle, fill) {
        const start = polarToCartesian(cx, cy, r, endAngle);
        const end = polarToCartesian(cx, cy, r, startAngle);

        const largeArc = endAngle - startAngle > 180 ? 1 : 0;

        const d = [
            'M', cx, cy,
            'L', start.x, start.y,
            'A', r, r, 0, largeArc, 0,
            end.x, end.y,
            'Z'
        ].join(' ');

        return `<path d="${d}" fill="${fill}"
                    stroke="#0A1030" stroke-width="2"></path>`;
    }

    function renderPieChart(paid, refunded) {
        const $svg = $('#statusPieChart');
        const total = paid + refunded;

        if (total <= 0) {
            $svg.html(`
                        <circle cx="105" cy="105" r="85"
                            fill="#172346"></circle>
                        <text x="105" y="110"
                            text-anchor="middle"
                            fill="#A5AEC5"
                            font-size="14"
                            font-weight="600">
                            No Data
                        </text>
                    `);
            return;
        }

        if (paid > 0 && refunded === 0) {
            $svg.html(`
                        <circle cx="105" cy="105" r="85"
                            fill="#28C58A"></circle>
                    `);
            return;
        }

        if (refunded > 0 && paid === 0) {
            $svg.html(`
                        <circle cx="105" cy="105" r="85"
                            fill="#F06472"></circle>
                    `);
            return;
        }

        const paidAngle = (paid / total) * 360;

        const slices = [
            drawSlice(105, 105, 85, 0, paidAngle, '#28C58A'),
            drawSlice(105, 105, 85, paidAngle, 360, '#F06472')
        ].join('');

        $svg.html(slices);
    }

    // Prevent transaction values from being interpreted as HTML.
    function escapeHtml(value) {
        return String(value ?? '').replace(/[&<>"']/g, char => ({
            '&': '&amp;',
            '<': '&lt;',
            '>': '&gt;',
            '"': '&quot;',
            "'": '&#39;'
        })[char]);
    }

    function renderView(data) {

        $('#kpiTotalRevenue').text(
            '$' + Number(data.totalRevenue || 0).toLocaleString('en-US', {
                minimumFractionDigits: 2,
                maximumFractionDigits: 2
            })
        );

        $('#kpiTotalTickets').text(Number(data.totalTickets || 0));

        $('#paidCountText').text(Number(data.paidCount || 0));

        $('#refundedCountText').text(Number(data.refundedCount || 0));

        renderPieChart(
            Number(data.paidCount || 0),
            Number(data.refundedCount || 0)
        );

        const rows = Array.isArray(data.transactions)
            ? data.transactions
            : [];

        if (!rows.length) {
            $('#txTableBody').html(`
                        <tr>
                            <td colspan="6" class="tx-empty">
                                No paid or refunded transactions in this period.
                            </td>
                        </tr>
                    `);
            return;
        }

        const html = rows.map(r => {

            const isPaid = r.status === 'Paid';

            const badge = isPaid
                ? 'tx-status-paid'
                : 'tx-status-refunded';

            const amount = Number(r.amount || 0).toLocaleString('en-US', {
                minimumFractionDigits: 2,
                maximumFractionDigits: 2
            });

            return `
                        <tr>
                            <td class="tx-receipt">
                                ${escapeHtml(r.receiptId || '-')}
                            </td>

                            <td>
                                ${escapeHtml(r.customer || 'Unknown')}
                            </td>

                            <td>
                                <span class="tx-status ${badge}">
                                    ${escapeHtml(r.status || '')}
                                </span>
                            </td>

                            <td>
                                ${escapeHtml(r.tickets ?? 0)}
                            </td>

                            <td class="tx-amount">
                                $${amount}
                            </td>

                            <td class="tx-muted">
                                ${escapeHtml(r.date || '')}
                            </td>
                        </tr>
                    `;
        }).join('');

        $('#txTableBody').html(html);
    }

    // Range filter
    $('#rangeFilterGroup button').on('click', function() {

        const $button = $(this);
        const range = $button.data('range');

        if ($button.hasClass('active')) {
            return;
        }

        $('#rangeFilterGroup button')
            .removeClass('active')
            .attr('aria-pressed', 'false');

        $button
            .addClass('active')
            .attr('aria-pressed', 'true');

        $('.tx-table-panel').addClass('tx-loading');
        $('#txTableBody').html(`
                    <tr>
                        <td colspan="6" class="tx-empty">
                            Loading transactions...
                        </td>
                    </tr>
                `);

        $.getJSON(endpointUrl, { range, json: true })
            .done(function(data) {
                renderView(data);
            })
            .fail(function() {
                $('#txTableBody').html(`
                            <tr>
                                <td colspan="6" class="tx-empty"
                                    style="color: #F06472;">
                                    Failed to load transactions. Please try again.
                                </td>
                            </tr>
                        `);
            })
            .always(function() {
                $('.tx-table-panel').removeClass('tx-loading');
            });
    });

    // Initial rendering
    renderView(initialData);
});
