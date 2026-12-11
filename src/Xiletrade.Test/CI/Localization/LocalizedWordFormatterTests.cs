using System.Globalization;
using Xiletrade.Library.Shared;

namespace Xiletrade.Test.CI.Localization;

public class LocalizedWordFormatterTests
{
    [Theory]
    [InlineData(0, "результатов")]
    [InlineData(1, "результат")]
    [InlineData(2, "результата")]
    [InlineData(4, "результата")]
    [InlineData(5, "результатов")]
    [InlineData(11, "результатов")]
    [InlineData(12, "результатов")]
    [InlineData(14, "результатов")]
    [InlineData(21, "результат")]
    [InlineData(22, "результата")]
    [InlineData(25, "результатов")]
    [InlineData(101, "результат")]
    [InlineData(111, "результатов")]
    [InlineData(-21, "результат")]
    [InlineData(long.MinValue, "результатов")]
    public void Russian_result_counts_use_the_correct_word_form(long count, string expected)
    {
        // The same translation is also a heading; its plural must not be changed globally.
        Assert.Equal(expected, LocalizedWordFormatter.Select(count, "результаты", "результаты", new CultureInfo("ru-RU")));
    }

    [Theory]
    [InlineData(1, "секунда", "секунды", "секунда")]
    [InlineData(22, "секунда", "секунды", "секунды")]
    [InlineData(12, "секунда", "секунды", "секунд")]
    [InlineData(5, "минута", "минуты", "минут")]
    [InlineData(21, "час", "часа", "час")]
    [InlineData(5, "день", "дня", "дней")]
    [InlineData(31, "день", "дня", "день")]
    [InlineData(5, "месяц", "месяца", "месяцев")]
    [InlineData(11, "год", "года", "лет")]
    [InlineData(21, "год", "года", "год")]
    [InlineData(2, "префикс", "префиксы", "префикса")]
    [InlineData(5, "суффикс", "суффиксы", "суффиксов")]
    [InlineData(2, "предмет", "предметы", "предмета")]
    [InlineData(5, "совпадение", "совпадения", "совпадений")]
    [InlineData(2, "Результат", "Результаты", "Результата")]
    public void Known_Russian_nouns_include_irregular_forms(long count, string singular, string plural, string expected)
    {
        Assert.Equal(expected, LocalizedWordFormatter.Select(count, singular, plural, new CultureInfo("ru")));
    }

    [Theory]
    [InlineData("en-US", 1, "result", "results", "result")]
    [InlineData("en-US", 0, "result", "results", "results")]
    [InlineData("en-US", 21, "result", "results", "results")]
    [InlineData("de-DE", 21, "Ergebnis", "Ergebnisse", "Ergebnisse")]
    [InlineData("ru-RU", 5, "новое слово", "новые слова", "новые слова")]
    [InlineData("ru-RU", 1, "новое слово", "новые слова", "новое слово")]
    [InlineData("ru-RU", 21, "с", "с", "с")]
    [InlineData("ru-RU", 5, "день", "custom translation", "custom translation")]
    public void Unknown_words_and_languages_keep_the_supplied_singular_plural_behavior(
        string culture, long count, string singular, string plural, string expected)
    {
        Assert.Equal(expected, LocalizedWordFormatter.Select(count, singular, plural, new CultureInfo(culture)));
    }
}
