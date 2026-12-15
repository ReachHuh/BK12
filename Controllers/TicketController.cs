using _bk12.DTOs;
using _bk12.Models;
using _bk12.Services;
using _bk12.Services.Payment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using System.Data;
using System.Security.Claims;

namespace _bk12.Controllers
{
    public class TicketController : Controller
    {
        private readonly Connection _db;
        private readonly KHQRService _khqrService;
        private readonly BakongService _bakongService;
        private readonly IConfiguration _config;
        private readonly PaymentVerificationService _paymentVerificationService;
        private readonly PaymentVerificationQueue _paymentVerificationQueue;
        private readonly KhqrRateLimiter _khqrRateLimiter;
        private readonly IMemoryCache _cache;

        public TicketController(
            Connection db,
            KHQRService khqrService,
            BakongService bakongService,
            IConfiguration config,
            PaymentVerificationService paymentVerificationService,
            PaymentVerificationQueue paymentVerificationQueue,
            KhqrRateLimiter khqrRateLimiter,
            IMemoryCache cache)
        {
            _db = db;
            _khqrService = khqrService;
            _bakongService = bakongService;
            _config = config;
            _paymentVerificationService = paymentVerificationService;
            _paymentVerificationQueue = paymentVerificationQueue;
            _khqrRateLimiter = khqrRateLimiter;
            _cache = cache;
        }

        [HttpGet]
        public async Task<IActionResult> Match_Ticket(int id)
        {
            if (id <= 0)
            {
                return RedirectToAction("Index", "Home");
            }

            SqlParameter[] parameters = {
                new SqlParameter("@Match_ID", id)
            };

            var dt = (DataTable)await _db.ExecuteDB("GET_MATCH_TICKET_DETAILS", parameters, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                TempData["Error"] = "Match not found or no longer available.";
                return RedirectToAction("Index", "Home");
            }

            DataRow row = dt.Rows[0];

            var viewModel = new MatchTicketViewModel
            {
                Match_ID = row["Match_ID"] != DBNull.Value ? Convert.ToInt32(row["Match_ID"]) : id,
                Schedule = row["Schedule"] != DBNull.Value ? Convert.ToDateTime(row["Schedule"]) : DateTime.Now,

                Home_Club_Name = row["Home_Club_Name"] != DBNull.Value ? row["Home_Club_Name"].ToString()! : "Home Club",
                Home_Club_Logo = row["Home_Club_Logo"] != DBNull.Value && !string.IsNullOrWhiteSpace(row["Home_Club_Logo"].ToString())
                    ? row["Home_Club_Logo"].ToString()!
                    : "/image/placeholder",

                Away_Club_Name = row["Away_Club_Name"] != DBNull.Value ? row["Away_Club_Name"].ToString()! : "Away Club",
                Away_Club_Logo = row["Away_Club_Logo"] != DBNull.Value && !string.IsNullOrWhiteSpace(row["Away_Club_Logo"].ToString())
                    ? row["Away_Club_Logo"].ToString()!
                    : "/image/placeholder",

                Stadium_Name = row["Stadium_Name"] != DBNull.Value ? row["Stadium_Name"].ToString()! : "Stadium",
                Stadium_IMG = row["Stadium_IMG"] != DBNull.Value && !string.IsNullOrWhiteSpace(row["Stadium_IMG"].ToString())
                    ? row["Stadium_IMG"].ToString()!
                    : "/image/placeholder",
                Stadium_Location = row["Stadium_Location"] != DBNull.Value ? row["Stadium_Location"].ToString()! : "Phnom Penh, Cambodia",
                Map_Url = row["Map_Url"] != DBNull.Value ? row["Map_Url"].ToString()! : string.Empty
            };

            return View(viewModel);
        }

        private async Task<object> CreateAndEncodeTicket(int saleId, int matchId, string zoneName, Guid groupUid)
        {


            var _dt = (DataTable)await _db.ExecuteDB("REMOVE_UNASSIGNED_TICKETS", returnTable: true);

            SqlParameter[] parameters = _db.CreateParams(
                ("@Group_UID", groupUid),
                ("@Match_ID", matchId),
                ("@Zone", zoneName),
                ("@Sale_ID", saleId)
            );

            var dt = (DataTable)await _db.ExecuteDB("CREATE_TICKET", parameters, returnTable: true);

            Guid ticketUid = Guid.Parse(dt.Rows[0]["Ticket_UID"].ToString()!);

            byte[] qrBytes = Global.GenerateQr(ticketUid);

            return new
            {
                zone = zoneName,
                uid = ticketUid.ToString(),
                qrImage = $"data:image/png;base64,{Convert.ToBase64String(qrBytes)}"
            };
        }

        [HttpGet]
        [Authorize(Roles = "Admin, Staff")]
        public IActionResult Ticket_Scan()
        {
            return View();
        }

        [Authorize(Roles = "Admin, Staff")]
        [HttpPost]
        public async Task<IActionResult> VerifyScannedCode(Guid scanneduid)
        {
            if (scanneduid == Guid.Empty)
            {
                return Json(new { success = false, message = "Invalid QR Code format." });
            }
            SqlParameter[] param = _db.CreateParams(
                ("@Ticket_UID", scanneduid)
            );
            var dt = (DataTable)await _db.ExecuteDB("VERIFY_TICKET_CODE", param, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return Json(new { success = false, message = "Ticket not found." });
            }

            string resultText = dt.Rows[0]["Result"]?.ToString() ?? "Ticket Not Found";
            int ticketCount = dt.Columns.Contains("TicketCount") && dt.Rows[0]["TicketCount"] != DBNull.Value
                ? Convert.ToInt32(dt.Rows[0]["TicketCount"])
                : 1;

            bool isSuccess = resultText.Equals("Ticket valid", StringComparison.OrdinalIgnoreCase);
            string displayMessage = isSuccess && ticketCount > 1
                ? $"{resultText} ({ticketCount} Group Tickets Admitted)"
                : resultText;

            return Json(new { success = isSuccess, message = displayMessage });
        }

        [Authorize(Roles = "Admin, Staff")]
        [HttpPost]
        public async Task<IActionResult> CommitScannedCode(Guid scanneduid)
        {
            if (scanneduid == Guid.Empty)
                return Json(new { success = false, message = "Invalid QR Code format." });

            SqlParameter[] param = _db.CreateParams(
                ("@Ticket_UID", scanneduid)
            );

            var dt = (DataTable)await _db.ExecuteDB(
                "COMMIT_TICKET_CODE", param, returnTable: true
            );

            if (dt == null || dt.Rows.Count == 0)
                return Json(new { success = false, message = "Ticket admission failed." });

            string result = dt.Rows[0]["Result"]?.ToString() ?? "Ticket admission failed.";

            bool success = result.Equals(
                "Ticket successfully used", StringComparison.OrdinalIgnoreCase
            );

            return Json(new { success, message = result });
        }

        [HttpPost]
        [Authorize(Roles = "User")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> InitiateKhqrPayment(int matchId, int zoneA_Qty, int zoneB_Qty, bool termsAccepted)
        {
            if (!termsAccepted)
            {
                return BadRequest(new { success = false, message = "Please accept the Terms of Service before buying tickets." });
            }

            int totalQty = zoneA_Qty + zoneB_Qty;

            if (zoneA_Qty < 0 || zoneB_Qty < 0 ||
                totalQty <= 0 || totalQty > 20)
            {
                return Json(new
                {
                    success = false,
                    message = "Select between 1 and 20 tickets."
                });
            }

            string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
            {
                return Json(new
                {
                    success = false,
                    message = "User session is invalid. Please log in again."
                });
            }

            string rateKey = $"user:{userId}";
            if (!_khqrRateLimiter.TryConsume(rateKey, out TimeSpan retryAfter, out _))
            {
                string waitText = retryAfter.TotalMinutes >= 1
                    ? $"{(int)Math.Ceiling(retryAfter.TotalMinutes)} minute(s)"
                    : $"{Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))} second(s)";

                return Json(new
                {
                    success = false,
                    rateLimited = true,
                    message = $"You can only generate 3 KHQR codes every 10 minutes. Try again in {waitText}."
                });
            }

            decimal zoneAPrice = _config.GetValue<decimal>("TicketPricing:ZoneA");
            decimal zoneBPrice = _config.GetValue<decimal>("TicketPricing:ZoneB");

            decimal amount = (zoneA_Qty * zoneAPrice) + (zoneB_Qty * zoneBPrice);

            SqlParameter[] saleParams = _db.CreateParams(
                ("@User_ID", userId),
                ("@Sale_Amount", amount),
                ("@Match_ID", matchId)
            );

            var saleDt = (DataTable)await _db.ExecuteDB("SALE_CREATE", saleParams, returnTable: true);

            if (saleDt == null || saleDt.Rows.Count == 0)
            {
                return Json(new
                {
                    success = false,
                    message = "Unable to create your booking."
                });
            }
            int saleId = Convert.ToInt32(saleDt.Rows[0]["Sale_ID"]);

            bool isGroup = totalQty > 1;
            Guid groupUid = isGroup ? Guid.NewGuid() : Guid.Empty;

            var generatedTickets = new List<object>();

            for (int i = 0; i < zoneA_Qty; i++)
            {
                generatedTickets.Add(
                    await CreateAndEncodeTicket(saleId, matchId, "A", groupUid)
                );
            }

            for (int j = 0; j < zoneB_Qty; j++)
            {
                generatedTickets.Add(
                    await CreateAndEncodeTicket(saleId, matchId, "B", groupUid)
                );
            }

            string accountId = _config["Bakong:AccountId"]!;
            string merchantId = _config["Bakong:MerchantId"]!;
            string acquiringBank = _config["Bakong:AcquiringBank"]!;
            string merchantName = _config["Bakong:MerchantName"] ?? "BK12";

            DateTime expiresAt = DateTime.UtcNow.AddMinutes(3);
            var khqr = _khqrService.GenerateMerchant(
                accountId,
                merchantId,
                acquiringBank,
                merchantName,
                amount,
                expiresAt
            );

            SqlParameter[] khqrParams = _db.CreateParams(
                ("@Sale_ID", saleId),
                ("@KHQR_Payload", khqr.Payload),
                ("@QR_MD5", khqr.MD5)
            );

            await _db.ExecuteDB(
                "SAVE_SALEKHQR",
                khqrParams,
                returnTable: true
            );

            _paymentVerificationQueue.Enqueue(new PaymentVerificationJob(saleId, userId, expiresAt));

            string qrBase64 = "data:image/png;base64," + Convert.ToBase64String(khqr.QRImage);

            return Json(new
            {
                success = true,
                saleId,
                md5 = khqr.MD5,
                zoneAPrice = zoneAPrice.ToString("0.00"),
                zoneBPrice = zoneBPrice.ToString("0.00"),
                amount = amount.ToString("0.00"),
                zoneA = zoneA_Qty,
                zoneB = zoneB_Qty,
                totalTickets = totalQty,
                qrImage = qrBase64,
                expiresAt = expiresAt.ToString("o")
            });
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> ConfirmKhqrAndIssueTickets(int saleId, string md5)
        {
            var (tx, reqJson, resJson, status) = await _bakongService.CheckTransaction(md5);

            bool isPaid = tx != null && tx.ResponseCode == 0 && tx.Data != null;

            if (!isPaid)
            {
                return Json(new
                {
                    success = false,
                    message = tx?.ResponseMessage ?? "Payment not detected yet. Please complete payment in Bakong and try again."
                });
            }

            return Json(new { success = false, message = "Wire your DB finalize + ticket QR payload here." });
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> VerifyPayment(int saleId)
        {
            string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
            {
                return Json(new
                {
                    success = false,
                    status = "Error",
                    message = "User session is invalid."
                });
            }

            var result = await _paymentVerificationService.VerifyAsync(saleId, userId);

            if (string.Equals(result.Status, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                var paidTickets = (DataTable)await _db.ExecuteDB(
                    "dbo.GET_MY_PAID_TICKETS",
                    _db.CreateParams(("@User_ID", userId)),
                    returnTable: true
                );

                var saleTickets = paidTickets == null || !paidTickets.Columns.Contains("Sale_ID")
                    ? Enumerable.Empty<DataRow>()
                    : paidTickets.AsEnumerable().Where(ticket =>
                        ticket["Sale_ID"] != DBNull.Value &&
                        Convert.ToInt32(ticket["Sale_ID"]) == saleId);

                var ticketPayloads = saleTickets
                    .Where(ticket => ticket["Ticket_UID"] != DBNull.Value)
                    .Select(ticket =>
                    {
                        string zone = ticket["Zone"]?.ToString()?.Trim() ?? string.Empty;
                        Guid ticketUid = Guid.Parse(ticket["Ticket_UID"].ToString()!);
                        decimal price = string.Equals(zone, "A", StringComparison.OrdinalIgnoreCase)
                            ? _config.GetValue<decimal>("TicketPricing:ZoneA")
                            : _config.GetValue<decimal>("TicketPricing:ZoneB");

                        return new
                        {
                            zone,
                            uid = ticketUid.ToString(),
                            price,
                            qrImage = "data:image/png;base64," + Convert.ToBase64String(Global.GenerateQr(ticketUid))
                        };
                    })
                    .ToList();

                if (ticketPayloads.Count > 0)
                {
                    int zoneA = ticketPayloads.Count(ticket => string.Equals(ticket.zone, "A", StringComparison.OrdinalIgnoreCase));
                    int zoneB = ticketPayloads.Count - zoneA;

                    return Json(new
                    {
                        result.Success,
                        result.Status,
                        result.Message,
                        tickets = ticketPayloads,
                        zoneA,
                        zoneB,
                        totalTickets = ticketPayloads.Count,
                        isGroup = ticketPayloads.Count > 1,
                        zoneAPrice = _config.GetValue<decimal>("TicketPricing:ZoneA"),
                        zoneBPrice = _config.GetValue<decimal>("TicketPricing:ZoneB"),
                        receipt = new
                        {
                            saleId,
                            receiptId = result.ReceiptId,
                            transactionHash = result.TransactionHash,
                            orderAmount = result.OrderAmount,
                            paidAmount = result.PaidAmount,
                            currency = result.Currency,
                            paidAtUtc = result.PaidAtUtc,
                            matchId = result.MatchId
                        }
                    });
                }
            }

            return Json(result);
        }
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Transaction(string range = "monthly", bool json = false)
        {
            string normalizedRange = (range ?? "monthly").Trim().ToLowerInvariant();
            if (normalizedRange != "weekly" && normalizedRange != "monthly" && normalizedRange != "yearly")
            {
                normalizedRange = "monthly";
            }

            SqlParameter[] parameters = _db.CreateParams(("@Range", normalizedRange));
            var dt = (DataTable)await _db.ExecuteDB("GET_TRANSACTION_SUMMARY", parameters, returnTable: true);

            var groupedSales = new Dictionary<int, Dictionary<string, object?>>();

            if (dt != null)
            {
                foreach (DataRow r in dt.Rows)
                {
                    int saleId = r["Sale_ID"] == DBNull.Value ? 0 : Convert.ToInt32(r["Sale_ID"]);
                    string receiptId = dt.Columns.Contains("Receipt_ID") && r["Receipt_ID"] != DBNull.Value
                        ? r["Receipt_ID"].ToString()!.Trim()
                        : "-";
                    string status = r["Sale_Status"] == DBNull.Value
                        ? string.Empty
                        : r["Sale_Status"].ToString()!.Trim();
                    decimal amount = r["Sale_Amount"] == DBNull.Value
                        ? 0m
                        : Convert.ToDecimal(r["Sale_Amount"]);
                    string? dateStr = r["TransactionDate"] == DBNull.Value
                        ? null
                        : Convert.ToDateTime(r["TransactionDate"]).ToString("yyyy-MM-dd HH:mm");

                    string userName = dt.Columns.Contains("UserName") && r["UserName"] != DBNull.Value
                        ? r["UserName"].ToString()!.Trim()
                        : string.Empty;
                    string email = dt.Columns.Contains("Email") && r["Email"] != DBNull.Value
                        ? r["Email"].ToString()!.Trim()
                        : string.Empty;
                    string customer = !string.IsNullOrEmpty(userName)
                        ? userName
                        : (!string.IsNullOrEmpty(email) ? email : "Unknown");

                    bool hasTicket = dt.Columns.Contains("Ticket_ID") && r["Ticket_ID"] != DBNull.Value;

                    if (!groupedSales.TryGetValue(saleId, out var saleItem))
                    {
                        saleItem = new Dictionary<string, object?>
                        {
                            ["receiptId"] = receiptId,
                            ["customer"] = customer,
                            ["status"] = status,
                            ["amount"] = amount,
                            ["tickets"] = hasTicket ? 1 : 0,
                            ["date"] = dateStr
                        };
                        groupedSales[saleId] = saleItem;
                    }
                    else if (hasTicket)
                    {
                        saleItem["tickets"] = Convert.ToInt32(saleItem["tickets"]) + 1;
                    }
                }
            }

            var rows = groupedSales.Values.ToList();

            decimal totalRevenue = rows
                .Where(x => string.Equals(x["status"]?.ToString(), "Paid", StringComparison.OrdinalIgnoreCase))
                .Sum(x => Convert.ToDecimal(x["amount"] ?? 0m));

            int paidCount = rows.Count(x => string.Equals(x["status"]?.ToString(), "Paid", StringComparison.OrdinalIgnoreCase));
            int refundedCount = rows.Count(x => string.Equals(x["status"]?.ToString(), "Refunded", StringComparison.OrdinalIgnoreCase));
            int totalTickets = rows.Sum(x => Convert.ToInt32(x["tickets"] ?? 0));

            var payload = new
            {
                range = normalizedRange,
                totalRevenue,
                totalTickets,
                paidCount,
                refundedCount,
                transactions = rows
            };

            if (json)
            {
                return Json(payload);
            }

            ViewBag.Range = normalizedRange;
            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalTickets = totalTickets;
            ViewBag.PaidCount = paidCount;
            ViewBag.RefundedCount = refundedCount;
            ViewBag.Transactions = rows;

            return View();
        }
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> My_Ticket()
        {
            string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userIdClaim) ||
                !Guid.TryParse(userIdClaim, out Guid userId))
            {
                return Challenge();
            }

            SqlParameter[] parameters = _db.CreateParams(
                ("@User_ID", userId)
            );

            var tickets = (DataTable)await _db.ExecuteDB(
                "dbo.GET_MY_PAID_TICKETS",
                parameters,
                returnTable: true
            );

            if (tickets != null)
            {
                tickets.Columns.Add("Home_Club_Name", typeof(string));
                tickets.Columns.Add("Away_Club_Name", typeof(string));
                tickets.Columns.Add("Stadium_Name", typeof(string));
                tickets.Columns.Add("Schedule", typeof(DateTime));

                foreach (DataRow ticket in tickets.Rows)
                {
                    int? matchId = ticket["Match_ID"] == DBNull.Value ? null : Convert.ToInt32(ticket["Match_ID"]);

                    SqlParameter[] matchParameters = _db.CreateParams(
                        ("@Match_ID", matchId)
                    );

                    var matchDt = (DataTable)await _db.ExecuteDB(
                        "GET_MATCH_TICKET_DETAILS",
                        matchParameters,
                        returnTable: true
                    );

                    if (matchDt != null && matchDt.Rows.Count > 0)
                    {
                        DataRow match = matchDt.Rows[0];

                        ticket["Home_Club_Name"] = match["Home_Club_Name"];
                        ticket["Away_Club_Name"] = match["Away_Club_Name"];
                        ticket["Stadium_Name"] = match["Stadium_Name"];
                        ticket["Schedule"] = match["Schedule"];
                    }
                }
            }

            ViewBag.ZoneAPrice = _config.GetValue<decimal>("TicketPricing:ZoneA");
            ViewBag.ZoneBPrice = _config.GetValue<decimal>("TicketPricing:ZoneB");

            return View(tickets);
        }

        [HttpGet]
        [Authorize(Roles = "Admin, ClubOwner")]
        public IActionResult Create_Ticket()
        {
            return View(new CreateTicketViewModel());
        }

        [HttpPost]
        [Authorize(Roles = "Admin, ClubOwner")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetCreateTicketTransactionsJson([FromBody] CreateTicketListJsonDto? dto)
        {
            if (!string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = "Invalid AJAX request." });
            }

            if (dto == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Invalid list request." });
            }

            int pageSize = dto.PageSize is 10 or 25 or 50 ? dto.PageSize : 10;
            var allTransactions = await LoadCreateTicketTransactionsAsync();
            string search = dto.Search?.Trim() ?? string.Empty;
            string status = dto.Status?.Trim() ?? "all";

            IEnumerable<CreateTicketTransactionRow> filtered = allTransactions;
            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(tx =>
                    tx.SaleId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    tx.ReceiptId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    tx.UserId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    tx.Customer.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    tx.MatchId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            if (string.Equals(status, "paid", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(tx => string.Equals(tx.Status, "Paid", StringComparison.OrdinalIgnoreCase));
            }
            else if (string.Equals(status, "refunded", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(tx => string.Equals(tx.Status, "Refunded", StringComparison.OrdinalIgnoreCase));
            }
            else if (string.Equals(status, "inactive", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(tx => tx.MatchInactive == 1);
            }

            var matchingTransactions = filtered.OrderByDescending(tx => tx.SaleId).ToList();
            int totalItems = matchingTransactions.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)pageSize));
            int page = Math.Clamp(dto.Page, 1, totalPages);
            var items = matchingTransactions.Skip((page - 1) * pageSize).Take(pageSize);

            return Json(new
            {
                success = true,
                items,
                page,
                pageSize,
                totalItems,
                totalPages,
                summary = new
                {
                    totalSales = allTransactions.Count,
                    paidSales = allTransactions.Count(tx => string.Equals(tx.Status, "Paid", StringComparison.OrdinalIgnoreCase)),
                    refundedSales = allTransactions.Count(tx => string.Equals(tx.Status, "Refunded", StringComparison.OrdinalIgnoreCase)),
                    ticketsIssued = allTransactions.Sum(tx => tx.TicketCount),
                    totalAmount = allTransactions.Sum(tx => tx.Amount)
                }
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin, ClubOwner")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RefundInactiveMatchSalesJson([FromBody] RefundInactiveMatchJsonDto? dto)
        {
            if (dto == null || dto.MatchId <= 0)
            {
                return Json(new { success = false, message = "Invalid Match ID." });
            }

            if (!await CanManageMatchTicketsAsync(dto.MatchId))
            {
                return Forbid();
            }

            SqlParameter[] parameters = _db.CreateParams(("@Match_ID", dto.MatchId));
            var dt = (DataTable)await _db.ExecuteDB("REFUND_INACTIVE_MATCH_SALES", parameters, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return Json(new { success = false, message = "Unable to refund sales for inactive match." });
            }

            bool ok = Convert.ToInt32(dt.Rows[0]["SuccessFlag"]) == 1;
            int affected = Convert.ToInt32(dt.Rows[0]["AffectedRows"]);
            string msg = dt.Rows[0]["MessageText"]?.ToString() ?? "Done.";
            if (ok)
            {
                InvalidateCreateTicketTransactionsCache();
            }

            return Json(new
            {
                success = ok,
                matchId = dto.MatchId,
                affectedRows = affected,
                message = msg
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin, ClubOwner")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateTicketByReceiptJson([FromBody] ReceiptTicketJsonDto? dto)
        {
            string receiptId = dto?.ReceiptId?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(receiptId))
            {
                return Json(new { success = false, message = "Receipt ID is required." });
            }

            SqlParameter[] parameters = _db.CreateParams(("@Receipt_ID", receiptId));
            var dt = (DataTable)await _db.ExecuteDB("GET_SALE_FOR_RECEIPT_TICKET", parameters, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return Json(new { success = false, message = $"No sale found for Receipt ID '{receiptId}'." });
            }

            DataRow row = dt.Rows[0];
            int existingCount = Convert.ToInt32(row["ExistingTicketCount"]);
            if (existingCount > 0)
            {
                return Json(new { success = false, message = $"Receipt '{receiptId}' already has {existingCount} ticket(s) in the database." });
            }

            int saleId = Convert.ToInt32(row["Sale_ID"]);
            int matchId = Convert.ToInt32(row["Match_ID"]);
            if (!await CanManageMatchTicketsAsync(matchId))
            {
                return Json(new { success = false, message = "You do not have access to this match's tickets." });
            }

            decimal saleAmount = row["Sale_Amount"] != DBNull.Value ? Convert.ToDecimal(row["Sale_Amount"]) : 0m;
            int zoneA = CalculateZoneATicketsFromAmount(saleAmount);
            int zoneB = 0;

            int created = await IssueTicketsForSaleAsync(saleId, matchId, zoneA, zoneB);
            InvalidateCreateTicketTransactionsCache();

            return Json(new
            {
                success = true,
                saleId,
                receiptId,
                ticketsCreated = created,
                message = $"Created {created} ticket(s) for Receipt '{receiptId}'."
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin, ClubOwner")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LookupExternalRefSaleJson([FromBody] ExternalRefLookupJsonDto? dto)
        {
            string externalRef = dto?.ExternalRef?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(externalRef))
            {
                return Json(new { success = false, message = "externalRef is required." });
            }

            SqlParameter[] parameters = _db.CreateParams(("@ExternalRef", externalRef));
            var dt = (DataTable)await _db.ExecuteDB("LOOKUP_EXTERNAL_REF_SALE", parameters, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return Json(new
                {
                    success = true,
                    found = false,
                    message = $"No Bakong log found with $.data.externalRef = '{externalRef}'."
                });
            }

            DataRow row = dt.Rows[0];
            int matchId = Convert.ToInt32(row["Match_ID"]);
            if (!await CanManageMatchTicketsAsync(matchId))
            {
                return Json(new { success = true, found = false, message = "No matching sale found for that externalRef." });
            }

            string code = row["ResponseCode"]?.ToString()?.Trim() ?? string.Empty;
            bool isPaidSuccess = code == "0";
            int existingTickets = Convert.ToInt32(row["ExistingTicketCount"]);

            string userName = row["UserName"]?.ToString()?.Trim() ?? string.Empty;
            string email = row["Email"]?.ToString()?.Trim() ?? string.Empty;
            string customerName = !string.IsNullOrEmpty(userName) ? userName : (!string.IsNullOrEmpty(email) ? email : "Unknown");

            decimal amountVal = decimal.TryParse(row["BakongAmount"]?.ToString(), out var bAmt)
                ? bAmt
                : (row["Sale_Amount"] != DBNull.Value ? Convert.ToDecimal(row["Sale_Amount"]) : 0m);

            return Json(new
            {
                success = true,
                found = true,
                externalRef,
                saleId = Convert.ToInt32(row["Sale_ID"]),
                userId = row["User_ID"]?.ToString() ?? string.Empty,
                customerName,
                matchId,
                responseCode = code,
                responseMessage = row["ResponseMessage"]?.ToString() ?? string.Empty,
                isPaidSuccess,
                amount = amountVal.ToString("0.00"),
                hasExistingTicket = existingTickets > 0,
                message = isPaidSuccess
                    ? "Sale matched from Bakong log. Choose whether to assign a new receipt and ticket."
                    : $"Matched externalRef, but responseCode is '{code}'."
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin, ClubOwner")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignTicketFromExternalRefJson([FromBody] AssignExternalRefTicketJsonDto? dto)
        {
            if (dto == null || dto.SaleId <= 0 ||
                string.IsNullOrWhiteSpace(dto.ExternalRef) ||
                string.IsNullOrWhiteSpace(dto.UserId))
            {
                return Json(new { success = false, message = "externalRef, Sale ID, and User ID are required." });
            }

            if (!Guid.TryParse(dto.UserId.Trim(), out Guid userId))
            {
                return Json(new { success = false, message = "Invalid User ID format." });
            }

            string externalRef = dto.ExternalRef.Trim();

            var lookupDt = (DataTable)await _db.ExecuteDB(
                "LOOKUP_EXTERNAL_REF_SALE",
                _db.CreateParams(("@ExternalRef", externalRef)),
                returnTable: true
            );

            if (lookupDt == null || lookupDt.Rows.Count == 0)
            {
                return Json(new { success = false, message = "No matching sale found for that externalRef." });
            }

            DataRow lookupRow = lookupDt.Rows[0];
            int ownedMatchId = Convert.ToInt32(lookupRow["Match_ID"]);
            bool sameSale = Convert.ToInt32(lookupRow["Sale_ID"]) == dto.SaleId &&
                Guid.TryParse(lookupRow["User_ID"]?.ToString(), out Guid saleUserId) && saleUserId == userId;

            if (!sameSale || !await CanManageMatchTicketsAsync(ownedMatchId))
            {
                return Json(new { success = false, message = "You do not have access to this match's tickets." });
            }

            string newReceiptId = $"RCP-{DateTime.UtcNow:yyyyMMddHHmmss}-{dto.SaleId}";

            SqlParameter[] parameters = _db.CreateParams(
                ("@ExternalRef", externalRef),
                ("@Sale_ID", dto.SaleId),
                ("@User_ID", userId),
                ("@New_Receipt_ID", newReceiptId)
            );

            var dt = (DataTable)await _db.ExecuteDB("ASSIGN_RECEIPT_FOR_EXTERNAL_REF_SALE", parameters, returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return Json(new { success = false, message = "Unable to assign receipt for this sale." });
            }

            DataRow row = dt.Rows[0];
            if (Convert.ToInt32(row["SuccessFlag"]) != 1)
            {
                return Json(new
                {
                    success = false,
                    message = row["MessageText"]?.ToString() ?? "Could not assign receipt."
                });
            }

            int matchId = Convert.ToInt32(row["Match_ID"]);
            decimal saleAmount = row["Sale_Amount"] != DBNull.Value ? Convert.ToDecimal(row["Sale_Amount"]) : 0m;
            int zoneA = CalculateZoneATicketsFromAmount(saleAmount);
            int zoneB = 0;

            int created = await IssueTicketsForSaleAsync(dto.SaleId, matchId, zoneA, zoneB);
            InvalidateCreateTicketTransactionsCache();

            return Json(new
            {
                success = true,
                saleId = dto.SaleId,
                userId = userId.ToString(),
                externalRef,
                receiptId = newReceiptId,
                ticketsCreated = created,
                message = $"Assigned new Receipt ID {newReceiptId} and created {created} ticket(s) for Sale #{dto.SaleId}."
            });
        }

        private async Task<List<CreateTicketTransactionRow>> LoadCreateTicketTransactionsAsync()
        {
            string cacheKey = GetCreateTicketTransactionsCacheKey();
            if (_cache.TryGetValue(cacheKey, out List<CreateTicketTransactionRow>? cachedTransactions) && cachedTransactions != null)
            {
                return cachedTransactions;
            }

            var dt = (DataTable)await _db.ExecuteDB(
                "GET_CREATE_TICKET_TRANSACTIONS",
                Array.Empty<SqlParameter>(),
                returnTable: true
            );

            var transactions = new List<CreateTicketTransactionRow>();
            if (dt != null)
            {
                var accessByMatch = new Dictionary<int, bool>();
                foreach (DataRow row in dt.Rows)
                {
                    int matchId = row["Match_ID"] == DBNull.Value ? 0 : Convert.ToInt32(row["Match_ID"]);
                    if (matchId <= 0)
                    {
                        continue;
                    }

                    if (!accessByMatch.TryGetValue(matchId, out bool canAccessMatch))
                    {
                        canAccessMatch = await CanManageMatchTicketsAsync(matchId);
                        accessByMatch[matchId] = canAccessMatch;
                    }

                    if (!canAccessMatch)
                    {
                        continue;
                    }

                    string userName = dt.Columns.Contains("UserName") && row["UserName"] != DBNull.Value
                        ? row["UserName"].ToString()!.Trim()
                        : string.Empty;
                    string email = dt.Columns.Contains("Email") && row["Email"] != DBNull.Value
                        ? row["Email"].ToString()!.Trim()
                        : string.Empty;

                    transactions.Add(new CreateTicketTransactionRow
                    {
                        SaleId = row["Sale_ID"] == DBNull.Value ? 0 : Convert.ToInt32(row["Sale_ID"]),
                        ReceiptId = dt.Columns.Contains("Receipt_ID") && row["Receipt_ID"] != DBNull.Value
                            ? row["Receipt_ID"].ToString()!.Trim()
                            : string.Empty,
                        UserId = row["User_ID"] == DBNull.Value ? string.Empty : row["User_ID"].ToString()!.Trim(),
                        Customer = !string.IsNullOrEmpty(userName) ? userName : (!string.IsNullOrEmpty(email) ? email : "Unknown"),
                        MatchId = matchId,
                        MatchInactive = dt.Columns.Contains("Match_Inactive") && row["Match_Inactive"] != DBNull.Value
                            ? Convert.ToInt32(row["Match_Inactive"])
                            : 0,
                        Status = row["Sale_Status"] == DBNull.Value ? string.Empty : row["Sale_Status"].ToString()!.Trim(),
                        TicketCount = dt.Columns.Contains("Ticket_Count") && row["Ticket_Count"] != DBNull.Value
                            ? Convert.ToInt32(row["Ticket_Count"])
                            : 0,
                        Amount = row["Sale_Amount"] == DBNull.Value ? 0m : Convert.ToDecimal(row["Sale_Amount"])
                    });
                }
            }

            _cache.Set(cacheKey, transactions, TimeSpan.FromSeconds(20));
            return transactions;
        }

        private string GetCreateTicketTransactionsCacheKey()
        {
            string scope = User.IsInRole("Admin")
                ? "admin"
                : User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown-owner";
            return $"create-ticket-transactions:{scope}";
        }

        private void InvalidateCreateTicketTransactionsCache()
        {
            _cache.Remove("create-ticket-transactions:admin");
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _cache.Remove($"create-ticket-transactions:{userId}");
            }
        }

        private int CalculateZoneATicketsFromAmount(decimal amount)
        {
            decimal zoneAPrice = _config.GetValue<decimal>("TicketPricing:ZoneA");
            if (zoneAPrice <= 0m || amount <= 0m)
            {
                return 1;
            }

            int qty = (int)Math.Round(amount / zoneAPrice, MidpointRounding.AwayFromZero);
            return qty > 0 ? qty : 1;
        }

        private async Task<bool> CanManageMatchTicketsAsync(int matchId)
        {
            if (User.IsInRole("Admin"))
            {
                return true;
            }

            if (!User.IsInRole("ClubOwner") || matchId <= 0 ||
                !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid currentUserId))
            {
                return false;
            }

            var matchDt = (DataTable)await _db.ExecuteDB(
                "GET_MATCH_BY_ID",
                _db.CreateParams(("@Match_ID", matchId)),
                returnTable: true
            );

            if (matchDt == null || matchDt.Rows.Count == 0 ||
                !matchDt.Columns.Contains("User_ID") || matchDt.Rows[0]["User_ID"] == DBNull.Value)
            {
                return false;
            }

            return Guid.TryParse(matchDt.Rows[0]["User_ID"].ToString(), out Guid matchOwnerId) &&
                matchOwnerId == currentUserId;
        }

        private async Task<int> IssueTicketsForSaleAsync(int saleId, int matchId, int zoneA, int zoneB)
        {
            bool isGroup = (zoneA + zoneB) > 1;
            Guid groupUid = isGroup ? Guid.NewGuid() : Guid.Empty;
            int created = 0;

            for (int i = 0; i < zoneA; i++)
            {
                await CreateAndEncodeTicket(saleId, matchId, "A", groupUid);
                created++;
            }

            for (int j = 0; j < zoneB; j++)
            {
                await CreateAndEncodeTicket(saleId, matchId, "B", groupUid);
                created++;
            }

            return created;
        }
    }
}
