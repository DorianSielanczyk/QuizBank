using System.Threading.Channels;

namespace QuizBank.Api.Services;

public class DistractorGenerationQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();

    public void Enqueue(int questionId) => _channel.Writer.TryWrite(questionId);

    public IAsyncEnumerable<int> DequeueAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
