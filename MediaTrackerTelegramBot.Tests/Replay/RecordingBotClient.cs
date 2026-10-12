using System.Text.Json;
using System.Text.Json.Nodes;
using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>
/// Stands in for Telegram and keeps what the handler sent. Every send funnels through
/// SendRequest, so this is the whole observable output.
/// </summary>
public sealed class RecordingBotClient : ITelegramBotClient
{
	public List<JsonObject> Sent { get; } = [];

	/// <summary>The bot the fixtures were captured with, so a message sent via it is recognised.</summary>
	public static readonly User Me = new()
	{
		Id = 7000000001,
		IsBot = true,
		FirstName = "Personal Media Tracker",
		Username = "sample_media_tracker_bot"
	};

	public bool LocalBotServer => false;
	public long BotId => Me.Id;
	public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
	public IExceptionParser ExceptionsParser { get; set; } = new DefaultExceptionParser();

	// nothing is sent, so nothing raises them
	public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest { add { } remove { } }
	public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived { add { } remove { } }

	public Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
	{
		Sent.Add(new JsonObject
		{
			["method"] = request.MethodName,
			["payload"] = JsonSerializer.SerializeToNode(request, request.GetType(), JsonBotAPI.Options)
		});

		return Task.FromResult(request is Telegram.Bot.Requests.GetMeRequest ? (TResponse)(object)Me : Blank<TResponse>());
	}

	// The handler discards every other response, so a blank instance is enough to keep it moving.
	private static TResponse Blank<TResponse>()
	{
		if (typeof(TResponse) == typeof(bool)) return (TResponse)(object)true;

		try
		{
			return Activator.CreateInstance<TResponse>();
		}
		catch (MissingMethodException)
		{
			return default!;
		}
	}

	public Task<bool> TestApi(CancellationToken cancellationToken = default) => Task.FromResult(true);

	public Task DownloadFile(string filePath, Stream destination, CancellationToken cancellationToken = default) =>
		throw new NotSupportedException();

	public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) =>
		throw new NotSupportedException();
}
