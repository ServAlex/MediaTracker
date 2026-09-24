using System.Text.Json;
using System.Text.Json.Nodes;
using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

/// <summary>
/// Passes everything through to the real client while recording it. Every send the handler
/// makes funnels through SendRequest, so this sees the whole outbound side.
/// </summary>
public sealed class CapturingBotClient(ITelegramBotClient inner) : ITelegramBotClient
{
	public bool LocalBotServer => inner.LocalBotServer;
	public long BotId => inner.BotId;

	public TimeSpan Timeout
	{
		get => inner.Timeout;
		set => inner.Timeout = value;
	}

	public IExceptionParser ExceptionsParser
	{
		get => inner.ExceptionsParser;
		set => inner.ExceptionsParser = value;
	}

	public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest
	{
		add => inner.OnMakingApiRequest += value;
		remove => inner.OnMakingApiRequest -= value;
	}

	public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived
	{
		add => inner.OnApiResponseReceived += value;
		remove => inner.OnApiResponseReceived -= value;
	}

	public Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
	{
		CaptureSession.Current?.AddOutbound(new JsonObject
		{
			["method"] = request.MethodName,
			["payload"] = JsonSerializer.SerializeToNode(request, request.GetType(), JsonBotAPI.Options)
		});

		return inner.SendRequest(request, cancellationToken);
	}

	public Task<bool> TestApi(CancellationToken cancellationToken = default) =>
		inner.TestApi(cancellationToken);

	public Task DownloadFile(string filePath, Stream destination, CancellationToken cancellationToken = default) =>
		inner.DownloadFile(filePath, destination, cancellationToken);

	public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) =>
		inner.DownloadFile(file, destination, cancellationToken);
}
