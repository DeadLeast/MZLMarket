using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Core;
using ArchiSteamFarm.Plugins.Interfaces;
using ArchiSteamFarm.Steam;
using ArchiSteamFarm.Steam.Data;
using ArchiSteamFarm.Steam.Integration;
using ArchiSteamFarm.Storage;
using ArchiSteamFarm.Web.Responses;
using JetBrains.Annotations;

namespace MyAwesomePlugin;

#pragma warning disable CA1812
[UsedImplicitly]
internal sealed class MZLMarket : IGitHubPluginUpdates, IBotCommand, IASF {
	private const string SteamCommunityUrl = "https://steamcommunity.com";
	private const int RubCurrencyCode = 5;
	private const int RubMinFeeCents = 83;
	private const int DefaultMinFeeCents = 1;

	private const string Usage =
		"Usage: sell [bot] <type> [price] [dry]\n" +
		"Type MHELP for details and examples.";

	private const string Help =
		"MZLMarket - sell items on the Steam Community Market\n" +
		"\n" +
		"Command:\n" +
		"  sell [bot] <type> [price] [dry]\n" +
		"\n" +
		"Types:\n" +
		"  cards  - trading cards\n" +
		"  foil   - foil trading cards\n" +
		"  bg     - profile backgrounds\n" +
		"  all    - every tradable and marketable item\n" +
		"\n" +
		"Price (optional, default is -1):\n" +
		"  -N     - N cents (kopecks) below the lowest listing, e.g. -1, -5\n" +
		"  +N     - N cents (kopecks) above the lowest listing\n" +
		"  -N%    - N percent below the lowest listing, e.g. -10%\n" +
		"  0      - same as the lowest listing\n" +
		"  5.50   - fixed price, as shown on the market\n" +
		"\n" +
		"dry - test run: shows what would be listed, sells nothing\n" +
		"\n" +
		"Examples:\n" +
		"  sell cards\n" +
		"  sell MyBot cards -5\n" +
		"  sell MyBot all 5.50 dry";

	private static string CurrentStep = "(не определён)";

	public string Name => nameof(MZLMarket);
	public string RepositoryName => "DeadLeast/MZLMarket";
	public Version Version => typeof(MZLMarket).Assembly.GetName().Version ?? throw new InvalidOperationException(nameof(Version));

	public Task OnLoaded(CancellationToken cancellationToken = default) => Task.CompletedTask;

	public Task OnASFInit(IReadOnlyDictionary<string, JsonElement>? additionalConfigProperties = null, CancellationToken cancellationToken = default) {
		_ = Task.Run(async () => {
			try {
				await Task.Delay(8000).ConfigureAwait(false);
				PrintBanner();
			} catch (Exception e) {
				ASF.ArchiLogger.LogGenericException(e);
			}
		}, CancellationToken.None);

		return Task.CompletedTask;
	}

	private void PrintBanner() {
		string tgLink = "https://t.me" + "/mzlka";
		string donateLink = "https://dalink.to" + "/mazilka";

		ASF.ArchiLogger.LogGenericInfo(
			"\n==========================================================================\n" +
			$" {Name} v{Version.ToString(3)} | продажа предметов на торговой площадке Steam\n" +
			$" Telegram: {tgLink}\n" +
			$" Поддержать: {donateLink}\n" +
			"=========================================================================="
		);
	}

	public async Task<string?> OnBotCommand(Bot bot, EBotUserAccess access, string message, string[] args, ulong steamID = 0, CancellationToken cancellationToken = default) {
		if (args.Length == 0) {
			return null;
		}

		string command = args[0].TrimStart('!').ToUpperInvariant();

		if ((command == "MHELP") || (command == "MH")) {
			return access >= EBotUserAccess.Master ? Help : null;
		}

		if (command != "SELL") {
			return null;
		}

		try {
			return await HandleSell(bot, access, args, cancellationToken).ConfigureAwait(false);
		} catch (Exception e) when (e is not OperationCanceledException) {
			ASF.ArchiLogger.LogGenericException(e);

			return "<" + bot.BotName + "> Ошибка на шаге «" + CurrentStep + "»: " + e.GetType().Name + ": " + e.Message;
		}
	}

	private static async Task<string?> HandleSell(Bot bot, EBotUserAccess access, string[] args, CancellationToken cancellationToken) {
		if (access < EBotUserAccess.Master) {
			return null;
		}

		bool dry = false;
		List<string> tokens = [];

		for (int i = 1; i < args.Length; i++) {
			if (string.Equals(args[i], "dry", StringComparison.OrdinalIgnoreCase)) {
				dry = true;
			} else {
				tokens.Add(args[i]);
			}
		}

		string? botNames = null;
		int typeCode;
		string priceText = "-1";

		if ((tokens.Count >= 1) && (ParseType(tokens[0]) != 0)) {
			typeCode = ParseType(tokens[0]);

			if (tokens.Count >= 2) {
				priceText = tokens[1];
			}
		} else if ((tokens.Count >= 2) && (ParseType(tokens[1]) != 0)) {
			botNames = tokens[0];
			typeCode = ParseType(tokens[1]);

			if (tokens.Count >= 3) {
				priceText = tokens[2];
			}
		} else {
			return Usage;
		}

		if (!ParsePriceSpec(priceText, out int kind, out int value)) {
			return "Invalid price \"" + priceText + "\".\n" + Usage;
		}

		HashSet<Bot>? bots;

		if (botNames == null) {
			bots = new HashSet<Bot> { bot };
		} else {
			bots = Bot.GetBots(botNames);
		}

		if ((bots == null) || (bots.Count == 0)) {
			return access >= EBotUserAccess.Owner ? "<" + botNames + "> Бот не найден!" : null;
		}

		IList<string?> results = await Utilities.InParallel(bots.Select(b => SellForBot(b, typeCode, kind, value, dry, cancellationToken)), cancellationToken).ConfigureAwait(false);
		List<string> responses = results.Where(r => !string.IsNullOrEmpty(r)).Select(r => r!).ToList();

		return responses.Count > 0 ? string.Join(Environment.NewLine, responses) : null;
	}

	private static int ParseType(string text) {
		switch (text.ToUpperInvariant()) {
			case "CARDS":
			case "CARD":
				return 1;
			case "FOIL":
			case "FOILS":
				return 2;
			case "BG":
			case "BGS":
			case "BACKGROUND":
			case "BACKGROUNDS":
				return 3;
			case "ALL":
				return 4;
			default:
				return 0;
		}
	}

	private static string TypeName(int typeCode) {
		switch (typeCode) {
			case 1:
				return "cards";
			case 2:
				return "foil";
			case 3:
				return "bg";
			default:
				return "all";
		}
	}

	private static bool ParsePriceSpec(string text, out int kind, out int value) {
		kind = 0;
		value = 0;

		if (text.Length == 0) {
			return false;
		}

		char first = text[0];

		if ((first == '-') || (first == '+')) {
			bool negative = first == '-';
			bool percent = text[text.Length - 1] == '%';
			string number = text.Substring(1, text.Length - (percent ? 2 : 1));

			if (!TryParseWholeNumber(number, out int amount)) {
				return false;
			}

			kind = percent ? 1 : 0;
			value = negative ? -amount : amount;

			return true;
		}

		if (text == "0") {
			return true;
		}

		int cents = ParseCustomPrice(text);

		if (cents <= 0) {
			return false;
		}

		kind = 2;
		value = cents;

		return true;
	}

	private static bool TryParseWholeNumber(string text, out int number) {
		number = 0;

		if ((text.Length == 0) || (text.Length > 6)) {
			return false;
		}

		foreach (char c in text) {
			if ((c < '0') || (c > '9')) {
				return false;
			}

			number = (number * 10) + (c - '0');
		}

		return true;
	}

	private static async Task<string?> SellForBot(Bot bot, int typeCode, int kind, int value, bool dry, CancellationToken cancellationToken) {
		if (!bot.IsConnectedAndLoggedOn) {
			return "<" + bot.BotName + "> Бот не в сети!";
		}

		CurrentStep = "LogStart";
		bot.ArchiLogger.LogGenericInfo("[MZLMarket] Загружаю инвентарь (тип: " + TypeName(typeCode) + (dry ? ", пробный прогон" : "") + ")...");

		CurrentStep = "LoadItems";
		Asset[] items = await LoadItems(bot, typeCode, cancellationToken).ConfigureAwait(false);

		if (items.Length == 0) {
			return "<" + bot.BotName + "> Подходящих для продажи предметов не найдено.";
		}

		bot.ArchiLogger.LogGenericInfo("[MZLMarket] Найдено предметов для продажи: " + items.Length.ToString(CultureInfo.InvariantCulture) + ".");

		CurrentStep = "GetMinFeeCents";
		int minFee = GetMinFeeCents(bot);

		CurrentStep = "SellAll";
		SellStats stats = new();
		await SellAll(bot, items, kind, value, minFee, dry, stats, cancellationToken).ConfigureAwait(false);

		bool confirmed = true;

		if (!dry) {
			CurrentStep = "ConfirmListings";
			confirmed = await ConfirmListings(bot, stats.Listed, cancellationToken).ConfigureAwait(false);
		}

		string total = items.Length.ToString(CultureInfo.InvariantCulture);
		string done = stats.Listed.ToString(CultureInfo.InvariantCulture);

		string result = dry
			? "<" + bot.BotName + "> Пробный прогон: выставил бы предметов: " + done + " из " + total + "."
			: "<" + bot.BotName + "> Готово! Выставлено предметов: " + done + " из " + total + ".";

		if (stats.Skipped > 0) {
			result += " Пропущено: " + stats.Skipped.ToString(CultureInfo.InvariantCulture) + ".";
		}

		if (stats.RateLimited) {
			result += " Steam ограничил запросы цен, остановился. Подожди несколько минут и повтори.";
		}

		if (!confirmed) {
			result += " Лоты ждут подтверждения: подтверди их вручную в приложении Steam.";
		}

		return result;
	}

	private static async Task<Asset[]> LoadItems(Bot bot, int typeCode, CancellationToken cancellationToken) {
		List<Asset> items = [];

		await foreach (Asset item in bot.ArchiHandler.GetMyInventoryAsync(cancellationToken: cancellationToken).ConfigureAwait(false)) {
			if (!item.Tradable || !item.Marketable) {
				continue;
			}

			bool match;

			switch (typeCode) {
				case 1:
					match = item.Type == EAssetType.TradingCard;

					break;
				case 2:
					match = item.Type == EAssetType.FoilTradingCard;

					break;
				case 3:
					match = item.Type == EAssetType.ProfileBackground;

					break;
				default:
					match = true;

					break;
			}

			if (match) {
				items.Add(item);
			}
		}

		return items.ToArray();
	}

	private const int PriceCacheMilliseconds = 600000;

	private static readonly Dictionary<string, CachedPrice> LowestCache = new();

	private sealed class CachedPrice {
		internal long At;
		internal int Cents;
	}

	private sealed class SellStats {
		internal int Listed;
		internal int Skipped;
		internal bool RateLimited;
	}

	private static int GetMinFeeCents(Bot bot) {
		int currency = (int) bot.WalletCurrency;

		if (currency <= 0) {
			currency = RubCurrencyCode;
		}

		if (currency == RubCurrencyCode) {
			return RubMinFeeCents;
		}

		bot.ArchiLogger.LogGenericWarning("[MZLMarket] Для валюты " + currency.ToString(CultureInfo.InvariantCulture) + " минимальная комиссия не определена, использую 1: цены могут быть неточными.");

		return DefaultMinFeeCents;
	}

	private static async Task SellAll(Bot bot, Asset[] items, int kind, int value, int minFee, bool dry, SellStats stats, CancellationToken cancellationToken) {
		Dictionary<string, int> priceCache = new();

		foreach (Asset item in items) {
			if (cancellationToken.IsCancellationRequested) {
				break;
			}

			CurrentStep = "SellAll/Description";
			string? marketHashName = item.Description?.MarketHashName;

			if (string.IsNullOrEmpty(marketHashName)) {
				stats.Skipped++;

				continue;
			}

			CurrentStep = "SellAll/GetSellerPrice";
			int sellerReceivesCents = await GetSellerPrice(bot, marketHashName, kind, value, minFee, priceCache, stats, cancellationToken).ConfigureAwait(false);

			if (sellerReceivesCents <= 0) {
				if (stats.RateLimited) {
					break;
				}

				stats.Skipped++;
				bot.ArchiLogger.LogGenericWarning("[MZLMarket] Не удалось определить цену для " + marketHashName + ", пропускаю.");

				continue;
			}

			CurrentStep = "SellAll/ListItemOnMarket";
			bool listed = dry || await ListItemOnMarket(bot, item, sellerReceivesCents).ConfigureAwait(false);

			if (listed) {
				stats.Listed++;

				CurrentStep = "SellAll/LogListed";
				bot.ArchiLogger.LogGenericInfo("[MZLMarket] " + (dry ? "Выставил бы" : "Выставлено") + ": " + marketHashName + " | на руки " + FormatCents(sellerReceivesCents) + " | покупатель заплатит " + FormatCents(BuyerTotal(sellerReceivesCents, minFee)));
			} else {
				stats.Skipped++;
			}

			CurrentStep = "SellAll/Delay";
			await Task.Delay(dry ? 0 : 1500, cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task<int> GetSellerPrice(Bot bot, string marketHashName, int kind, int value, int minFee, Dictionary<string, int> priceCache, SellStats stats, CancellationToken cancellationToken) {
		int minBuyer = 3 * minFee;

		if (kind == 2) {
			return BuyerToSeller(value < minBuyer ? minBuyer : value, minFee);
		}

		if (priceCache.TryGetValue(marketHashName, out int cached)) {
			return cached;
		}

		string cacheKey = ((int) bot.WalletCurrency).ToString(CultureInfo.InvariantCulture) + "|" + marketHashName;
		int lowest = -1;
		bool fromCache = false;

		lock (LowestCache) {
			if (LowestCache.TryGetValue(cacheKey, out CachedPrice? entry) && ((Environment.TickCount64 - entry.At) < PriceCacheMilliseconds)) {
				lowest = entry.Cents;
				fromCache = true;
			}
		}

		if (!fromCache) {
			CurrentStep = "GetSellerPrice/FetchLowestBuyerCents";

			for (int attempt = 1; attempt <= 3; attempt++) {
				lowest = await FetchLowestBuyerCents(bot, marketHashName).ConfigureAwait(false);

				if (lowest >= 0) {
					break;
				}

				if (attempt < 3) {
					int waitSeconds = 20 * attempt;
					bot.ArchiLogger.LogGenericWarning("[MZLMarket] Steam не отдал цену (похоже на лимит запросов), жду " + waitSeconds.ToString(CultureInfo.InvariantCulture) + " с...");
					await Task.Delay(waitSeconds * 1000, cancellationToken).ConfigureAwait(false);
				}
			}

			if (lowest >= 0) {
				lock (LowestCache) {
					LowestCache[cacheKey] = new CachedPrice { At = Environment.TickCount64, Cents = lowest };
				}
			}
		}

		if (lowest < 0) {
			stats.RateLimited = true;

			return 0;
		}

		int seller = 0;

		if (lowest > 0) {
			long raw = kind == 1 ? lowest + (((long) lowest * value) / 100) : (long) lowest + value;
			int target = raw < minBuyer ? minBuyer : (int) raw;

			seller = BuyerToSeller(target, minFee);
			priceCache[marketHashName] = seller;

			bot.ArchiLogger.LogGenericInfo("[MZLMarket] " + marketHashName + ": минимальная цена на площадке " + FormatCents(lowest) + (fromCache ? " (из кэша)" : "") + ", целевая цена " + FormatCents(target));
		}

		if (!fromCache) {
			await Task.Delay(4000, cancellationToken).ConfigureAwait(false);
		}

		return seller;
	}

	private static int BuyerTotal(int sellerCents, int minFee) {
		int steamFee = (sellerCents * 5) / 100;

		if (steamFee < minFee) {
			steamFee = minFee;
		}

		int publisherFee = (sellerCents * 10) / 100;

		if (publisherFee < minFee) {
			publisherFee = minFee;
		}

		return sellerCents + steamFee + publisherFee;
	}

	private static int BuyerToSeller(int buyerTargetCents, int minFee) {
		int low = 1;
		int high = buyerTargetCents;
		int best = 0;

		while (low <= high) {
			int mid = low + ((high - low) / 2);

			if (BuyerTotal(mid, minFee) <= buyerTargetCents) {
				best = mid;
				low = mid + 1;
			} else {
				high = mid - 1;
			}
		}

		return best;
	}

	private static string FormatCents(int cents) {
		int fraction = cents % 100;

		return (cents / 100).ToString(CultureInfo.InvariantCulture) + "." + (fraction < 10 ? "0" : "") + fraction.ToString(CultureInfo.InvariantCulture);
	}

	private static async Task<bool> ConfirmListings(Bot bot, int listedCount, CancellationToken cancellationToken) {
		if (listedCount <= 0) {
			return true;
		}

		if (!bot.HasMobileAuthenticator) {
			bot.ArchiLogger.LogGenericWarning("[MZLMarket] У бота нет мобильного аутентификатора ASF: подтверди лоты (" + listedCount.ToString(CultureInfo.InvariantCulture) + ") вручную в приложении Steam.");

			return false;
		}

		bot.ArchiLogger.LogGenericInfo("[MZLMarket] Подтверждаю лоты (" + listedCount.ToString(CultureInfo.InvariantCulture) + ") в Steam Guard...");
		await Task.Delay(2000, cancellationToken).ConfigureAwait(false);
		await bot.Actions.HandleTwoFactorAuthenticationConfirmations(true, acceptedType: SteamKit2.EMobileConfirmationType.MarketListing, cancellationToken: cancellationToken).ConfigureAwait(false);

		return true;
	}

	private static async Task<int> FetchLowestBuyerCents(Bot bot, string marketHashName) {
		try {
			string encodedName = Uri.EscapeDataString(marketHashName);
			int currencyCode = (int) bot.WalletCurrency;

			if (currencyCode <= 0) {
				currencyCode = RubCurrencyCode;
			}

			Uri requestUri = new(SteamCommunityUrl + "/market/priceoverview/?appid=753&currency=" + currencyCode.ToString(CultureInfo.InvariantCulture) + "&market_hash_name=" + encodedName);
			ObjectResponse<JsonElement>? response = ASF.WebBrowser != null
				? await ASF.WebBrowser.UrlGetToJsonObject<JsonElement>(requestUri, maxTries: 1).ConfigureAwait(false)
				: await bot.ArchiWebHandler.UrlGetToJsonObjectWithSession<JsonElement>(requestUri, maxTries: 1).ConfigureAwait(false);

			if (response == null) {
				return -1;
			}

			if (!response.Content.TryGetProperty("lowest_price", out JsonElement lowestPriceElem)) {
				return 0;
			}

			return ParseSteamPriceToCents(lowestPriceElem.GetString());
		} catch (Exception e) when (e is not OperationCanceledException) {
			bot.ArchiLogger.LogGenericWarning("[MZLMarket] Ошибка запроса цены " + marketHashName + ": " + e.GetType().Name + ": " + e.Message);

			return -1;
		}
	}

	private static async Task<bool> ListItemOnMarket(Bot bot, Asset item, int priceCents) {
		Uri sellUri = new(SteamCommunityUrl + "/market/sellitem/");
		Uri refererUri = new(SteamCommunityUrl + "/my/inventory/");

		Dictionary<string, string> data = new(6) {
			{ "appid", "753" },
			{ "contextid", "6" },
			{ "assetid", item.AssetID.ToString(CultureInfo.InvariantCulture) },
			{ "amount", "1" },
			{ "price", priceCents.ToString(CultureInfo.InvariantCulture) }
		};

		ObjectResponse<JsonElement>? response = await bot.ArchiWebHandler.UrlPostToJsonObjectWithSession<JsonElement>(sellUri, data: data, referer: refererUri).ConfigureAwait(false);

		if (response == null) {
			bot.ArchiLogger.LogGenericWarning("[MZLMarket] Steam не ответил на выставление лота.");

			return false;
		}

		if (response.Content.TryGetProperty("success", out JsonElement success) && (success.ValueKind == JsonValueKind.True)) {
			return true;
		}

		string? message = response.Content.TryGetProperty("message", out JsonElement messageElement) ? messageElement.GetString() : null;
		bot.ArchiLogger.LogGenericWarning("[MZLMarket] Steam отклонил лот: " + (message ?? "без пояснения"));

		return false;
	}

	private static int ParseCustomPrice(string mode) {
		int whole = 0;
		int fraction = 0;
		int fractionDigits = 0;
		bool hasSeparator = false;
		bool hasDigit = false;

		foreach (char c in mode) {
			if ((c == '.') || (c == ',')) {
				if (hasSeparator) {
					return 0;
				}

				hasSeparator = true;

				continue;
			}

			if ((c < '0') || (c > '9')) {
				return 0;
			}

			hasDigit = true;

			if (!hasSeparator) {
				whole = (whole * 10) + (c - '0');

				if (whole > 1000000) {
					return -1;
				}
			} else if (fractionDigits < 2) {
				fraction = (fraction * 10) + (c - '0');
				fractionDigits++;
			}
		}

		if (!hasDigit) {
			return 0;
		}

		if (fractionDigits == 1) {
			fraction *= 10;
		}

		int cents = (whole * 100) + fraction;

		return cents > 0 ? cents : -1;
	}

	private static int ParseSteamPriceToCents(string? priceString) {
		if (string.IsNullOrEmpty(priceString)) {
			return 0;
		}

		long digitsValue = 0;
		int totalDigits = 0;
		int pendingSeparator = -1;
		int lastSeparator = -1;

		foreach (char c in priceString) {
			if ((c == '.') || (c == ',')) {
				pendingSeparator = totalDigits;

				continue;
			}

			if ((c < '0') || (c > '9')) {
				continue;
			}

			if (pendingSeparator >= 0) {
				lastSeparator = pendingSeparator;
				pendingSeparator = -1;
			}

			if (totalDigits >= 12) {
				return 0;
			}

			digitsValue = (digitsValue * 10) + (c - '0');
			totalDigits++;
		}

		if (totalDigits == 0) {
			return 0;
		}

		int digitsAfter = lastSeparator >= 0 ? totalDigits - lastSeparator : 0;
		long cents = digitsAfter switch {
			1 => digitsValue * 10,
			2 => digitsValue,
			_ => digitsValue * 100
		};

		return cents > 100000000 ? 0 : (int) cents;
	}
}
#pragma warning restore CA1812
