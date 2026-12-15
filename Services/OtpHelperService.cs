using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;

namespace _bk12.Services;

public class OtpHelperService
{
    private readonly Connection _db;
    private readonly EmailService _emailService;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly ILogger<OtpHelperService> _logger;

    public OtpHelperService(
        Connection db,
        EmailService emailService,
        IWebHostEnvironment webHostEnvironment,
        ILogger<OtpHelperService> logger)
    {
        _db = db;
        _emailService = emailService;
        _webHostEnvironment = webHostEnvironment;
        _logger = logger;
    }
    public async Task GenerateAndSendOtpAsync(Guid userId, string email, string otpPurpose)
    {
        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var parameters = _db.CreateParams(
            ("@User_ID", userId),
            ("@OTP_Code", otp),
            ("@Otp_purpose", otpPurpose),
            ("@Expiry_Date", DateTime.Now.AddMinutes(3)));
        await _db.ExecuteDB("UPSERT_EMAIL_OTP", parameters);

        var templatePath = Path.Combine(_webHostEnvironment.ContentRootPath, "Models", "LoginOtpEmail.html");
        string emailBody;

        if (File.Exists(templatePath))
        {
            emailBody = await File.ReadAllTextAsync(templatePath);
            emailBody = emailBody.Replace("{otp}", otp);
        }
        else
        {
            _logger.LogError("LoginOtpEmail.html not found at path: {Path}.", templatePath);
            emailBody = $"<p>Your BK12 Verification Code is: <strong>{otp}</strong>. Expires in 3 minutes.</p>";
        }

        await _emailService.SendEmailAsync(
            email,
            "BK12 Verification Code",
            emailBody
        );
    }
}
