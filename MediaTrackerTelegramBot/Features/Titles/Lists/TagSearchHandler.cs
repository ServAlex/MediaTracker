using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>A new message, unlike paging: the relations message it is pressed under stays.</summary>
public sealed class TagSearchHandler(TitleListPresenter presenter) : CallbackHandler<TagSearchData>
{
	protected override async Task HandleAsync(TagSearchData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(data.Hashtag, status: null, page: 0);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
