using _bk12.Data;
using _bk12.Models;
using _bk12.Services.Payment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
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

        public TicketController(
            Connection db,
            KHQRService khqrService,
            BakongService bakongService,
            IConfiguration config,
            PaymentVerificationService paymentVerificationService)
        {
            _db = db;
            _khqrService = khqrService;
            _bakongService = bakongService;
            _config = config;
            _paymentVerificationService = paymentVerificationService;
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
        [Authorize]
        public async Task<IActionResult> InitiateKhqrPayment(int matchId, int zoneA_Qty, int zoneB_Qty)
        {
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

            decimal zoneAPrice = _config.GetValue<decimal>("TicketPricing:ZoneA");
            decimal zoneBPrice = _config.GetValue<decimal>("TicketPricing:ZoneB");

            decimal amount = (zoneA_Qty * zoneAPrice) + (zoneB_Qty * zoneBPrice);

            string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userIdClaim) || !Guid.TryParse(userIdClaim, out Guid userId))
            {
                return Json(new
                {
                    success = false,
                    message = "User session is invalid. Please log in again."
                });
            }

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
            
            return Json(result);
        }
    }
}