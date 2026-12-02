using System;
using System.Collections.Generic;
using System.Globalization;

namespace OnlineStoreCart
{
    // Контракт для товарів, які можна додавати до кошика.
    public interface IPriced
    {
        string Name { get; }
        decimal Price { get; }
    }

    // Товар інтернет-магазину.
    public class Product : IPriced
    {
        public string Name { get; }
        public decimal Price { get; }

        public Product(string name, decimal price)
        {
            Name = name;
            Price = price;
        }
    }

    // Дані, які передаються підписникам події зміни суми.
    public class TotalChangedEventArgs : EventArgs
    {
        public decimal OldTotal { get; }
        public decimal NewTotal { get; }

        public TotalChangedEventArgs(decimal oldTotal, decimal newTotal)
        {
            OldTotal = oldTotal;
            NewTotal = newTotal;
        }
    }

    // Узагальнений кошик. Тип T повинен реалізовувати IPriced.
    public class Cart<T> where T : IPriced
    {
        private readonly List<T> _items = new();
        private Func<decimal, decimal>? _discount;

        public event EventHandler<TotalChangedEventArgs>? TotalChanged;

        public int Count => _items.Count;

        public void Add(T item)
        {
            decimal oldTotal = GetTotal();
            _items.Add(item);
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, GetTotal()));
        }

        public bool Remove(string name)
        {
            int index = _items.FindIndex(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
                return false;

            decimal oldTotal = GetTotal();
            _items.RemoveAt(index);
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, GetTotal()));
            return true;
        }

        public decimal GetTotal()
        {
            decimal subtotal = 0m;
            foreach (T item in _items)
                subtotal += item.Price;

            decimal result = _discount?.Invoke(subtotal) ?? subtotal;
            return Math.Max(result, 0m);
        }

        public decimal GetSubtotal()
        {
            decimal sum = 0m;
            foreach (T item in _items)
                sum += item.Price;
            return sum;
        }

        public void ForEach(Action<T> action)
        {
            foreach (T item in _items)
                action(item);
        }

        public void SetDiscount(Func<decimal, decimal>? discount)
        {
            decimal oldTotal = GetTotal();
            _discount = discount;
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, GetTotal()));
        }

        protected virtual void OnTotalChanged(TotalChangedEventArgs e)
        {
            TotalChanged?.Invoke(this, e);
        }
    }

    internal class Program
    {
        private const decimal FreeDeliveryLimit = 1000m;

        private static readonly Dictionary<string, Func<decimal, decimal>> PromoCodes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["SALE10"] = total => total * 0.90m,
                ["MINUS100"] = total => Math.Max(total - 100m, 0m),
                ["BIG20"] = total => total >= 2000m ? total * 0.80m : total
            };

        private static void Main()
        {
            var cart = new Cart<Product>();

            // Початкові дані для демонстрації роботи програми.
            cart.Add(new Product("Навушники", 800m));
            cart.Add(new Product("Чохол", 300m));
            cart.Add(new Product("Зарядний пристрій", 450m));

            // Підписник 1: іменований метод.
            cart.TotalChanged += ShowNewTotal;

            // Підписник 2: лямбда-вираз із замиканням.
            int changesCount = 0;
            EventHandler<TotalChangedEventArgs> counterHandler =
                (sender, e) => changesCount++;
            cart.TotalChanged += counterHandler;

            Console.WriteLine("  Кошик інтернет-магазину  ");
            Console.WriteLine("Початкові товари завантажено. Події відстежуються з цього моменту.");

            bool running = true;
            while (running)
            {
                Console.WriteLine("\n МЕНЮ  ");
                Console.WriteLine("1. Вихід");
                Console.WriteLine("2. Додати товар");
                Console.WriteLine("3. Прибрати товар");
                Console.WriteLine("4. Показати кошик");
                Console.WriteLine("5. Ввести промокод");
                Console.WriteLine("6. Скасувати промокод");
                Console.WriteLine("7. Показати кількість змін суми");
                int choice = ReadInt("Ваш вибір: ", 1, 7);

                switch (choice)
                {
                    case 1:
                        running = false;
                        break;
                    case 2:
                        AddProduct(cart);
                        break;
                    case 3:
                        RemoveProduct(cart);
                        break;
                    case 4:
                        ShowCart(cart);
                        break;
                    case 5:
                        ApplyPromoCode(cart);
                        break;
                    case 6:
                        cart.SetDiscount(null);
                        Console.WriteLine("Промокод скасовано.");
                        break;
                    case 7:
                        Console.WriteLine($"Кількість змін суми за сеанс: {changesCount}");
                        break;
                }
            }

            // Демонстрація відписки від обробника-лямбди.
            cart.TotalChanged -= counterHandler;
            Console.WriteLine($"Роботу завершено. За сеанс зафіксовано змін суми: {changesCount}.");
        }

        private static void ShowNewTotal(object? sender, TotalChangedEventArgs e)
        {
            Console.WriteLine($"\n[Подія TotalChanged] Стара сума: {Money(e.OldTotal)}; нова сума: {Money(e.NewTotal)}.");
        }

        private static void AddProduct(Cart<Product> cart)
        {
            string name = ReadNonEmpty("Назва товару: ");
            decimal price = ReadDecimal("Ціна товару (грн): ", 0.01m);
            cart.Add(new Product(name, price));
            Console.WriteLine("Товар додано.");
        }

        private static void RemoveProduct(Cart<Product> cart)
        {
            string name = ReadNonEmpty("Введіть назву товару для видалення: ");
            if (cart.Remove(name))
                Console.WriteLine("Товар видалено.");
            else
                Console.WriteLine("Товар із такою назвою не знайдено.");
        }

        private static void ShowCart(Cart<Product> cart)
        {
            Console.WriteLine("\n  Вміст кошика  ");
            if (cart.Count == 0)
                Console.WriteLine("Кошик порожній.");
            else
            {
                int number = 0;
                cart.ForEach(product =>
                {
                    number++;
                    Console.WriteLine($"{number}. {product.Name} — {Money(product.Price)}");
                });
            }

            Console.WriteLine($"Сума товарів без знижки: {Money(cart.GetSubtotal())}");
            Console.WriteLine($"До сплати: {Money(cart.GetTotal())}");
            ShowDeliveryInfo(cart.GetTotal());
        }

        private static void ApplyPromoCode(Cart<Product> cart)
        {
            string code = ReadNonEmpty("Введіть промокод (SALE10, MINUS100, BIG20): ").ToUpperInvariant();
            if (PromoCodes.TryGetValue(code, out Func<decimal, decimal>? discount))
            {
                cart.SetDiscount(discount);
                Console.WriteLine($"Промокод {code} застосовано.");
            }
            else
            {
                Console.WriteLine("Невідомий промокод. Суму кошика не змінено.");
            }
        }

        private static void ShowDeliveryInfo(decimal total)
        {
            if (total >= FreeDeliveryLimit)
                Console.WriteLine("Доставка безкоштовна!");
            else
                Console.WriteLine($"До безкоштовної доставки залишилося: {Money(FreeDeliveryLimit - total)}.");
        }

        private static string ReadNonEmpty(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(input))
                    return input.Trim();

                Console.WriteLine("Поле не може бути порожнім.");
            }
        }

        private static decimal ReadDecimal(string prompt, decimal min)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine();

                // Підтримуються як кома, так і крапка в десятковому дробі.
                string normalized = (input ?? "").Trim().Replace(',', '.');
                if (decimal.TryParse(normalized, NumberStyles.Number,
                    CultureInfo.InvariantCulture, out decimal value) && value >= min)
                    return value;

                Console.WriteLine($"Некоректне значення. Введіть число не менше {min}.");
            }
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

        private static string Money(decimal value) =>
            value.ToString("0.00", CultureInfo.InvariantCulture) + " грн";
    }
}
