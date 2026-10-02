using MediaTrackerTelegramBot.Features.TelegramWorker;

namespace MediaTrackerTelegramBot.Tests;

public sealed class ShortIdTests
{
	[Fact]
	public void Reads_back_what_it_wrote_in_22_separator_free_characters()
	{
		for (var i = 0; i < 1000; i++)
		{
			var id = Guid.NewGuid();
			var written = ShortId.Write(id);

			Assert.Equal(22, written.Length);
			Assert.DoesNotContain(':', written);
			Assert.Equal(id, ShortId.Read(written));
		}
	}

	[Theory]
	[InlineData("")]
	[InlineData("tooShort")]
	[InlineData("0123456789abcdef0123456789abcdef")]
	[InlineData("!!!!!!!!!!!!!!!!!!!!!!")]
	public void Reads_nothing_from_what_it_did_not_write(string raw)
	{
		Assert.Null(ShortId.Read(raw));
	}
}
