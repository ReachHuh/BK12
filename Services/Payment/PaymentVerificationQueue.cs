using System.Threading.Channels;

namespace _bk12.Services.Payment
{
    public sealed record PaymentVerificationJob(int SaleId, Guid UserId, DateTime ExpiresAtUtc);

    public sealed class PaymentVerificationQueue
    {
        private readonly Channel<PaymentVerificationJob> _jobs =
            Channel.CreateUnbounded<PaymentVerificationJob>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> _queuedSales = new();

        public bool Enqueue(PaymentVerificationJob job)
        {
            if (!_queuedSales.TryAdd(job.SaleId, 0))
            {
                return false;
            }

            if (_jobs.Writer.TryWrite(job))
            {
                return true;
            }

            _queuedSales.TryRemove(job.SaleId, out _);
            return false;
        }

        public IAsyncEnumerable<PaymentVerificationJob> ReadAllAsync(CancellationToken cancellationToken) =>
            _jobs.Reader.ReadAllAsync(cancellationToken);

        public void Complete(int saleId) => _queuedSales.TryRemove(saleId, out _);
    }
}
