using System.Threading.Channels;
using LibreOfficeToPdf.Options;
using Microsoft.Extensions.Options;

namespace LibreOfficeToPdf.Services;

public sealed class PdfJobQueue : IPdfJobQueue
{
    private readonly Channel<PdfJobRequest> _channel;

    public PdfJobQueue(IOptions<JobQueueOptions> options)
    {
        _channel = Channel.CreateBounded<PdfJobRequest>(new BoundedChannelOptions(options.Value.ChannelCapacity)
        {
            SingleReader = false,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public bool TryEnqueue(PdfJobRequest request) => _channel.Writer.TryWrite(request);

    public IAsyncEnumerable<PdfJobRequest> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
