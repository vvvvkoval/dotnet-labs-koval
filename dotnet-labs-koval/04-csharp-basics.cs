using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

public record Offer(string Shop, string Product, string Category, decimal Price, bool InStock);
public record WishItem(string Product, decimal MaxPrice);

internal class Program
{
    private static List<Offer> _offers = new();
    private static readonly List<WishItem> Wishes = new()
    {
        new("Ноутбук Lenovo IdeaPad", 26000m),
        new("Ноутбук ASUS VivoBook", 28000m),
        new("Смартфон Samsung Galaxy A55", 17000m),
        new("Смартфон Xiaomi Redmi Note 13", 11000m),
        new("Навушники Bluetooth", 2500m)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    private static async Task Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        bool running = true;

        while (running)
        {
            Console.WriteLine("\n  ПОРІВНЯННЯ ЦІН ");
            Console.WriteLine("1. Вихід");
            Console.WriteLine("2. Завантажити пропозиції (одночасно)");
            Console.WriteLine("3. Завантажити пропозиції (послідовно)");
            Console.WriteLine("4. Найдешевша пропозиція кожного товару");
            Console.WriteLine("5. Статистика за категоріями");
            Console.WriteLine("6. Пошук у ціновому діапазоні");
            Console.WriteLine("7. Список бажань");
            Console.WriteLine("8. Зберегти звіт у JSON");
            int choice = ReadInt("Ваш вибір: ", 1, 8);

            switch (choice)
            {
                case 1: running = false; break;
                case 2: await LoadOffersAsync(parallel: true); break;
                case 3: await LoadOffersAsync(parallel: false); break;
                case 4: ShowCheapestOffers(); break;
                case 5: ShowCategoryStatistics(); break;
                case 6: SearchPriceRange(); break;
                case 7: ShowWishList(); break;
                case 8: await SaveReportAsync(); break;
            }
        }

        Console.WriteLine("Роботу програми завершено.");
    }

    // Три незалежні асинхронні джерела — імітація трьох інтернет-магазинів.
    private static async Task<List<Offer>> LoadTechnoMarketAsync()
    {
        await Task.Delay(1200);
        return new()
        {
            new("ТехноМаркет", "Ноутбук Lenovo IdeaPad", "Ноутбуки", 24999m, true),
            new("ТехноМаркет", "Ноутбук ASUS VivoBook", "Ноутбуки", 27999m, true),
            new("ТехноМаркет", "Смартфон Samsung Galaxy A55", "Смартфони", 16999m, true),
            new("ТехноМаркет", "Смартфон Xiaomi Redmi Note 13", "Смартфони", 10999m, true),
            new("ТехноМаркет", "Навушники Bluetooth", "Аксесуари", 2199m, true),
            new("ТехноМаркет", "Миша Logitech M185", "Аксесуари", 499m, false),
            new("ТехноМаркет", "Планшет Samsung Tab A9", "Планшети", 7999m, true),
            new("ТехноМаркет", "Фітнес-браслет Mi Band 8", "Аксесуари", 1299m, false)
        };
    }

    private static async Task<List<Offer>> LoadDigitalPlusAsync()
    {
        await Task.Delay(1700);
        return new()
        {
            new("ЦифраПлюс", "Ноутбук Lenovo IdeaPad", "Ноутбуки", 25499m, true),
            new("ЦифраПлюс", "Ноутбук ASUS VivoBook", "Ноутбуки", 27499m, true),
            new("ЦифраПлюс", "Смартфон Samsung Galaxy A55", "Смартфони", 17299m, false),
            new("ЦифраПлюс", "Смартфон Xiaomi Redmi Note 13", "Смартфони", 11299m, true),
            new("ЦифраПлюс", "Навушники Bluetooth", "Аксесуари", 1999m, true),
            new("ЦифраПлюс", "Миша Logitech M185", "Аксесуари", 549m, false),
            new("ЦифраПлюс", "Планшет Samsung Tab A9", "Планшети", 7799m, true),
            new("ЦифраПлюс", "Фітнес-браслет Mi Band 8", "Аксесуари", 1199m, false)
        };
    }

    private static async Task<List<Offer>> LoadElectroWorldAsync()
    {
        await Task.Delay(900);
        return new()
        {
            new("Електросвіт", "Ноутбук Lenovo IdeaPad", "Ноутбуки", 24799m, false),
            new("Електросвіт", "Ноутбук ASUS VivoBook", "Ноутбуки", 28199m, true),
            new("Електросвіт", "Смартфон Samsung Galaxy A55", "Смартфони", 16499m, true),
            new("Електросвіт", "Смартфон Xiaomi Redmi Note 13", "Смартфони", 10799m, false),
            new("Електросвіт", "Навушники Bluetooth", "Аксесуари", 2299m, true),
            new("Електросвіт", "Миша Logitech M185", "Аксесуари", 519m, false),
            new("Електросвіт", "Планшет Samsung Tab A9", "Планшети", 8199m, true),
            new("Електросвіт", "Фітнес-браслет Mi Band 8", "Аксесуари", 1249m, false)
        };
    }

    private static async Task LoadOffersAsync(bool parallel)
    {
        Console.WriteLine(parallel ? "\nОдночасне завантаження..." : "\nПослідовне завантаження...");
        var stopwatch = Stopwatch.StartNew();
        List<Offer>[] parts;

        if (parallel)
        {
            parts = await Task.WhenAll(
                LoadTechnoMarketAsync(),
                LoadDigitalPlusAsync(),
                LoadElectroWorldAsync());
        }
        else
        {
            parts = new[]
            {
                await LoadTechnoMarketAsync(),
                await LoadDigitalPlusAsync(),
                await LoadElectroWorldAsync()
            };
        }

        stopwatch.Stop();
        _offers = parts.SelectMany(part => part).ToList();

        Console.WriteLine($"Завантажено пропозицій: {_offers.Count}");
        Console.WriteLine($"Час виконання: {stopwatch.ElapsedMilliseconds} мс");
        Console.WriteLine("Дані трьох магазинів успішно об'єднано.");
    }

    private static void ShowCheapestOffers()
    {
        if (!HasData()) return;

        Console.WriteLine("\n--- Найдешевші пропозиції товарів ---");
        var result = _offers
            .GroupBy(o => o.Product)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                Product = g.Key,
                Cheapest = g.Where(o => o.InStock).Any()
                    ? g.Where(o => o.InStock).MinBy(o => o.Price)
                    : null
            });

        foreach (var item in result)
        {
            if (item.Cheapest is null)
                Console.WriteLine($"{item.Product}: немає в наявності в жодному магазині.");
            else
                Console.WriteLine($"{item.Product}: {item.Cheapest.Price:N2} грн — {item.Cheapest.Shop}");
        }
    }

    private static void ShowCategoryStatistics()
    {
        if (!HasData()) return;

        Console.WriteLine("\n--- Статистика за категоріями ---");
        var stats = _offers
            .GroupBy(o => o.Category)
            .Select(g => new
            {
                Category = g.Key,
                Count = g.Count(),
                MinPrice = g.Min(o => o.Price),
                AveragePrice = g.Average(o => o.Price),
                MaxPrice = g.Max(o => o.Price),
                InStockCount = g.Count(o => o.InStock)
            })
            .OrderBy(s => s.Category);

        foreach (var s in stats)
        {
            Console.WriteLine($"{s.Category}: пропозицій — {s.Count}, в наявності — {s.InStockCount}");
            Console.WriteLine($"  Мінімальна: {s.MinPrice:N2} грн; середня: {s.AveragePrice:N2} грн; максимальна: {s.MaxPrice:N2} грн");
        }
    }

    private static void SearchPriceRange()
    {
        if (!HasData()) return;

        decimal min = ReadDecimal("Мінімальна ціна (грн): ");
        decimal max = ReadDecimal("Максимальна ціна (грн): ");

        if (min > max)
        {
            Console.WriteLine("Помилка: мінімальна ціна не може бути більшою за максимальну.");
            return;
        }

        // Query-синтаксис LINQ: фільтрація, сортування і проєкція.
        var found =
            from offer in _offers
            where offer.InStock && offer.Price >= min && offer.Price <= max
            orderby offer.Price, offer.Shop
            select new
            {
                offer.Product,
                offer.Category,
                offer.Shop,
                offer.Price
            };

        Console.WriteLine("\n--- Пропозиції у заданому діапазоні ---");
        if (!found.Any())
        {
            Console.WriteLine("Наявних пропозицій у цьому ціновому діапазоні не знайдено.");
            return;
        }

        foreach (var offer in found)
            Console.WriteLine($"{offer.Product} | {offer.Shop} | {offer.Price:N2} грн | {offer.Category}");
    }

    private static void ShowWishList()
    {
        if (!HasData()) return;

        Console.WriteLine("\n--- Список бажань покупця ---");
        // Join за назвою товару: показуємо лише наявні пропозиції не дорожче бажаної ціни.
        var matches =
            from wish in Wishes
            join offer in _offers on wish.Product equals offer.Product
            where offer.InStock && offer.Price <= wish.MaxPrice
            orderby wish.Product, offer.Price
            select new
            {
                wish.Product,
                wish.MaxPrice,
                offer.Shop,
                offer.Price
            };

        foreach (var wish in Wishes)
        {
            var items = matches.Where(m => m.Product == wish.Product).ToList();
            Console.WriteLine($"\n{wish.Product} (бажана ціна до {wish.MaxPrice:N2} грн):");
            if (items.Count == 0)
                Console.WriteLine("  Відповідних пропозицій немає.");
            else
                foreach (var item in items)
                    Console.WriteLine($"  {item.Shop}: {item.Price:N2} грн");
        }
    }

    private static async Task SaveReportAsync()
    {
        if (!HasData()) return;

        var report = _offers
            .GroupBy(o => o.Product)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var available = g.Where(o => o.InStock).ToList();
                var cheapest = available.MinBy(o => o.Price);
                return new
                {
                    Product = g.Key,
                    Category = g.First().Category,
                    CheapestPrice = cheapest?.Price,
                    Shop = cheapest?.Shop,
                    Availability = cheapest is null ? "Немає в наявності" : "Є в наявності",
                    OffersCount = g.Count()
                };
            })
            .ToList();

        string json = JsonSerializer.Serialize(report, JsonOptions);
        try
        {
            await File.WriteAllTextAsync("price-report.json", json);
            Console.WriteLine("Звіт успішно збережено у файл price-report.json.");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"Не вдалося зберегти звіт: {ex.Message}");
        }
    }

    private static bool HasData()
    {
        if (_offers.Count > 0) return true;
        Console.WriteLine("Дані ще не завантажено. Спочатку виберіть пункт 2 або 3.");
        return false;
    }

    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
                return value;
            Console.WriteLine($"Введіть ціле число від {min} до {max}.");
        }
    }

    private static decimal ReadDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string input = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) && value >= 0)
                return value;
            Console.WriteLine("Некоректне число. Спробуйте ще раз (можна використовувати кому або крапку).");
        }
    }
}
