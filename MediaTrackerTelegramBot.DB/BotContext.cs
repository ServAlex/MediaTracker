using MediaTrackerTelegramBot.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerTelegramBot.DB;

public class BotContext(DbContextOptions<BotContext> options) : DbContext(options)
{
	public DbSet<ChatConfig> ChatConfigs { get; set; }
}