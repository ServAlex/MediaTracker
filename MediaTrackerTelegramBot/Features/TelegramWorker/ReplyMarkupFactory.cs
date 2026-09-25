using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Builds the inline keyboards. Every button carries a <see cref="ReplyData"/> encoded by
/// <see cref="ReplyDataCodec"/>, which is why this needs the database.
/// </summary>
public sealed class ReplyMarkupFactory(BotContext dbContext)
{
	public async Task<InlineKeyboardMarkup> SetChatRoleAsync()
	{
		var availableRoles = Enum.GetValues<ChatRole>();

		var markup = await Task.WhenAll(availableRoles
			.Select(async r => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(r) ?? "noname",
					await ReplyDataCodec.EncodeAsync(new SetRoleData(r), dbContext))
			})
			.ToList());

		return new InlineKeyboardMarkup(markup);
	}

	public async Task<InlineKeyboardMarkup> SetStatusMenuAsync(Guid id)
	{
		var availableStatuses = Enum.GetValues<TitleStatus>();
		var markup = await Task.WhenAll(
			availableStatuses.Select(async s => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(s) ?? "noname",
					await ReplyDataCodec.EncodeAsync(new TitleSetStatusData(id, s), dbContext))
			}).ToList());

		return new InlineKeyboardMarkup(markup);
	}

	public async Task<InlineKeyboardMarkup> TitleAsync(TitleDto title)
	{
		return new InlineKeyboardMarkup(
			new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					"Show details",
					await ReplyDataCodec.EncodeAsync(new TitleDetailsData(title.Id), dbContext)),
				InlineKeyboardButton.WithCallbackData(
					"Set status ...",
					await ReplyDataCodec.EncodeAsync(new TitleSetStatusShowMenuData(title.Id), dbContext)),
			});
	}

	public async Task<InlineKeyboardMarkup> ListWithStatusAsync(Dictionary<TitleStatus, int> statusCounts)
	{
		var availableStatuses = Enum.GetValues<TitleStatus>();
		var markup = await Task.WhenAll(
			availableStatuses.Select(async s => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					$"{Enum.GetName(s) ?? "noname"} ({statusCounts.GetValueOrDefault(s, 0)})",
					await ReplyDataCodec.EncodeAsync(new ListTitlesWithStatusData(s), dbContext))
			}).ToList());

		return new InlineKeyboardMarkup(markup);
	}

	public async Task<InlineKeyboardMarkup> TitleDetailsMenuAsync(TitleDto title)
	{
		return new InlineKeyboardMarkup(
			new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					"Rename ...",
					await ReplyDataCodec.EncodeAsync(new TitleRenameData(title.Id, title.Name, title.MainSourceLink),
						dbContext)),
			});
	}

	public static ReplyKeyboardMarkup Menu()
	{
		var keyboard = new ReplyKeyboardMarkup([
			["📺 My Titles", "➕ Add Title"],
			["🔍 Search"]
		])
		{
			ResizeKeyboard = true,      // shrink to fit buttons instead of full-size keys
			OneTimeKeyboard = false,    // true = keyboard hides after one tap
			IsPersistent = true         // keep it visible even after IsSelectionRequired-type UI actions
		};

		return keyboard;
	}
}
