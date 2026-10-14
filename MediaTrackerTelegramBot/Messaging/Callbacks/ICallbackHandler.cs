using MediaTrackerTelegramBot.Messaging.Buttons;
namespace MediaTrackerTelegramBot.Messaging.Callbacks;

/// <summary>
/// Handles one kind of button press. Implement <see cref="CallbackHandler{TData}"/> rather
/// than this; registration picks new handlers up on its own.
/// </summary>
public interface ICallbackHandler
{
	Type DataType { get; }

	Task HandleAsync(ReplyData data, CallbackContext context, CancellationToken ct);
}

public abstract class CallbackHandler<TData> : ICallbackHandler where TData : ReplyData
{
	public Type DataType => typeof(TData);

	public Task HandleAsync(ReplyData data, CallbackContext context, CancellationToken ct) =>
		HandleAsync((TData)data, context, ct);

	protected abstract Task HandleAsync(TData data, CallbackContext context, CancellationToken ct);
}
