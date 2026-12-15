using System;
using System.Collections.Concurrent;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using _bk12.Data;
using _bk12.Models.Payment;

namespace _bk12.Services.Payment
{
    public class PaymentVerificationService
    {
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> SaleVerificationLocks = new();
        private readonly Connection _db;
        private readonly BakongService _bakongService;

        public PaymentVerificationService(
            Connection db,
            BakongService bakongService)
        {
            _db = db;
            _bakongService = bakongService;
        }
        static string generateReceipt()
        {
            string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            string receiptId = "";
            Random r = new Random();
            for (int i = 0; i < 15; i++)
            {
                if (i == 4)
                {
                    receiptId += "-";
                }
                else
                {
                    receiptId += chars[r.Next(chars.Length)];
                }
            }
            return receiptId;
        }
        public async Task<PaymentVerificationResult> VerifyAsync(int saleId, Guid userId)
        {
            if (saleId <= 0)
            {
                return await VerifyCoreAsync(saleId, userId);
            }

            SemaphoreSlim saleLock = SaleVerificationLocks.GetOrAdd(saleId, _ => new SemaphoreSlim(1, 1));
            await saleLock.WaitAsync();
            try
            {
                return await VerifyCoreAsync(saleId, userId);
            }
            finally
            {
                saleLock.Release();
            }
        }

        private async Task<PaymentVerificationResult> VerifyCoreAsync(int saleId, Guid userId)
        {
            if (saleId <= 0)
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Error",
                    Message = "Invalid booking reference (Sale ID missing)."
                };
            }

            SqlParameter[] parameters = _db.CreateParams(
                ("@Sale_ID", saleId),
                ("@User_ID", userId)
            );

            var saleDt = (DataTable)await _db.ExecuteDB("GET_SALE_FOR_VERIFY",parameters,returnTable: true);

            if (saleDt == null || saleDt.Rows.Count == 0)
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Error",
                    Message = "Booking not found."
                };
            }

            DataRow sale = saleDt.Rows[0];
            string status = sale["Sale_Status"]?.ToString() ?? string.Empty;
            decimal expectedAmount = sale.Table.Columns.Contains("Total_Amount") && sale["Total_Amount"] != DBNull.Value
                ? Convert.ToDecimal(sale["Total_Amount"])
                : sale.Table.Columns.Contains("Sale_Amount") && sale["Sale_Amount"] != DBNull.Value
                    ? Convert.ToDecimal(sale["Sale_Amount"])
                    : 0m;
            int? matchId = sale.Table.Columns.Contains("Match_ID") && sale["Match_ID"] != DBNull.Value
                ? Convert.ToInt32(sale["Match_ID"])
                : null;

            if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                return new PaymentVerificationResult
                {
                    Success = true,
                    Status = "Paid",
                    Message = "Payment confirmed! Your tickets are ready.",
                    ReceiptId = ReadOptionalString(sale, "Receipt_ID"),
                    TransactionHash = ReadOptionalString(sale, "Transaction_Hash"),
                    OrderAmount = expectedAmount,
                    PaidAmount = ReadOptionalDecimal(sale, "Paid_Amount") ?? expectedAmount,
                    Currency = "USD",
                    PaidAtUtc = ReadOptionalDate(sale, "Paid_Date", "PaidAtUtc", "TransactionDate"),
                    MatchId = matchId
                };
            }

            if (string.Equals(status, "Expired", StringComparison.OrdinalIgnoreCase))
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Expired",
                    Message = "This booking has expired."
                };
            }

            string md5 = sale["QR_MD5"]?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(md5))
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Error",
                    Message = "Booking has no payment QR."
                };
            }

            var result = await _bakongService.CheckTransaction(md5);
            var transaction = result.Transaction;

            bool isPaid = transaction != null
                          && transaction.ResponseCode == 0
                          && transaction.Data != null;

            // Validate amount & currency against the order receipt
            if (isPaid && expectedAmount > 0)
            {
                bool currencyMatches = string.Equals(transaction!.Data!.Currency, "USD", StringComparison.OrdinalIgnoreCase);
                bool amountMatches = transaction.Data.Amount >= expectedAmount;

                if (!currencyMatches || !amountMatches)
                {
                    await SaveBakongLog(
                        saleId,
                        md5,
                        transaction.Data.Hash,
                        "v1/check_transaction_by_md5",
                        (short)result.HttpStatus,
                        "Error",
                        result.RequestJson,
                        result.ResponseJson
                    );

                    return new PaymentVerificationResult
                    {
                        Success = false,
                        Status = "Error",
                        Message = "Paid amount or currency does not match the booking receipt."
                    };
                }
            }

            string logStatus = isPaid
                ? "Success"
                : transaction == null
                ? "Failed"
                : transaction.ErrorCode == 1 || transaction.ResponseCode == 1
                ? "NotFound"
                : "Pending";

            await SaveBakongLog(
                saleId,
                md5,
                transaction?.Data?.Hash,
                "v1/check_transaction_by_md5",
                (short)result.HttpStatus,
                logStatus,
                result.RequestJson,
                result.ResponseJson
            );

            if (!isPaid)
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Pending",
                    Message = "Waiting for Bakong payment confirmation..."
                };
            }

            string? transactionHash = transaction!.Data!.Hash;

            if (string.IsNullOrWhiteSpace(transactionHash))
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Error",
                    Message = "Bakong transaction hash is missing."
                };
            }
            string receiptId = generateReceipt();
            SqlParameter[] confirmParams = _db.CreateParams(
                ("@Sale_ID", saleId),
                ("@User_ID", userId),
                ("@Transaction_Hash", transactionHash),
                ("@Match_ID", matchId),
                ("@Receipt_ID", receiptId)
            );

            var confirmResult = (DataTable)await _db.ExecuteDB("CONFIRM_SALE_PAYMENT",confirmParams,returnTable: true);

            int rowsAffected = Convert.ToInt32(
                confirmResult.Rows[0]["RowsAffected"]
            );

            if (rowsAffected == 0)
            {
                return new PaymentVerificationResult
                {
                    Success = false,
                    Status = "Pending",
                    Message = "Payment could not be confirmed. Please try again."
                };
            }

            return new PaymentVerificationResult
            {
                Success = true,
                Status = "Paid",
                Message = "Payment confirmed! Your tickets are now active.",
                ReceiptId = receiptId,
                TransactionHash = transactionHash,
                OrderAmount = expectedAmount,
                PaidAmount = transaction.Data.Amount,
                Currency = transaction.Data.Currency,
                PaidAtUtc = transaction.Data.CreatedDateMs.HasValue
                    ? DateTimeOffset.FromUnixTimeMilliseconds((long)transaction.Data.CreatedDateMs.Value).UtcDateTime
                    : DateTime.UtcNow,
                MatchId = matchId
            };
        }

        private static string? ReadOptionalString(DataRow row, string columnName) =>
            row.Table.Columns.Contains(columnName) && row[columnName] != DBNull.Value
                ? row[columnName].ToString()?.Trim()
                : null;

        private static decimal? ReadOptionalDecimal(DataRow row, string columnName) =>
            row.Table.Columns.Contains(columnName) && row[columnName] != DBNull.Value
                ? Convert.ToDecimal(row[columnName])
                : null;

        private static DateTime? ReadOptionalDate(DataRow row, params string[] columnNames)
        {
            foreach (string columnName in columnNames)
            {
                if (row.Table.Columns.Contains(columnName) && row[columnName] != DBNull.Value &&
                    DateTime.TryParse(row[columnName].ToString(), out DateTime date))
                    return date.ToUniversalTime();
            }

            return null;
        }

        private async Task SaveBakongLog(
            int saleId,
            string md5,
            string? transactionHash,
            string endpoint,
            short? httpStatus,
            string verificationStatus,
            string requestJson,
            string responseJson
            )
        {
            SqlParameter[] parameters = _db.CreateParams(
                ("@Sale_ID", saleId),
                ("@QR_MD5", md5),
                ("@Transaction_Hash", (object?)transactionHash ?? DBNull.Value),
                ("@API_Endpoint", endpoint),
                ("@HTTP_Status", (object?)httpStatus ?? DBNull.Value),
                ("@Verification_Status", verificationStatus),
                ("@Request_JSON", requestJson),
                ("@Response_JSON", responseJson)
            );

            await _db.ExecuteDB("SAVE_BAKONG_LOG", parameters, returnTable: false);
        }
    }
}
