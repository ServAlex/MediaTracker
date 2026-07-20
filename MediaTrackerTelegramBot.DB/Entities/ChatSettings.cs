using System.ComponentModel.DataAnnotations;
using MediaTrackerTelegramBot.DB.Enums;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerTelegramBot.DB.Entities;

[PrimaryKey(nameof(ChatId))]
public class ChatConfig
{
	public long ChatId { get; set; }
	public ChatRole Role { get; set; }
	[MaxLength(255)]
	public required string ChatName { get; set; }
}