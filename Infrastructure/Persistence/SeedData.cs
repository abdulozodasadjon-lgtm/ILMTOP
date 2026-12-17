using ILMTOP.Domain.Entities;

namespace ILMTOP.Infrastructure.Persistence;

internal static class SeedData
{
    public static readonly Category[] Categories =
    [
        new() { Id = 1, NameRu = "Английский язык", NameTj = "Забони англисӣ", Icon = "language", Count = 24, Slug = "angliyskiy-yazyk" },
        new() { Id = 2, NameRu = "Ментальная арифметика", NameTj = "Ҳисоби равонӣ", Icon = "calculate", Count = 18, Slug = "mentalnaya-arifmetika" },
        new() { Id = 3, NameRu = "Футбол", NameTj = "Футбол", Icon = "sports_soccer", Count = 31, Slug = "futbol" },
        new() { Id = 4, NameRu = "Плавание", NameTj = "Шиноварӣ", Icon = "pool", Count = 12, Slug = "plavanie" },
        new() { Id = 5, NameRu = "Программирование", NameTj = "Барноманависӣ", Icon = "code", Count = 16, Slug = "programmirovanie" },
        new() { Id = 6, NameRu = "Подготовка к НЦТ", NameTj = "Тайёрӣ ба НМТ", Icon = "school", Count = 20, Slug = "podgotovka-k-nct" },
        new() { Id = 7, NameRu = "Рисование", NameTj = "Расмкашӣ", Icon = "palette", Count = 15, Slug = "risovanie" },
        new() { Id = 8, NameRu = "Шахматы", NameTj = "Шоҳмот", Icon = "chess", Count = 14, Slug = "shakhmaty" }
    ];

    public static readonly EducationCenter[] Centers =
    [
        new() { Id = "smart-kids", Name = "Smart Kids", District = "Сино", Landmark = "82 мкр", Address = "ул. Лохути 14", Rating = 4.9, Reviews = 124, MinPrice = 250, Discount = 15, FreeTrial = true, Verified = true, Category = "Английский язык", Age = "6–13 лет", AgeMin = 6, AgeMax = 13, Image = "https://images.unsplash.com/photo-1509062522246-3755977927d7?auto=format&fit=crop&w=900&q=80", Lat = 38.565, Lng = 68.790 },
        new() { Id = "avicenna", Name = "Avicenna Education", District = "Фирдавси", Landmark = "Центр", Address = "пр. Рудаки 78", Rating = 4.8, Reviews = 96, MinPrice = 380, Discount = 10, FreeTrial = true, Verified = true, Category = "Программирование", Age = "8–17 лет", AgeMin = 8, AgeMax = 17, Image = "https://images.unsplash.com/photo-1503676260728-1c00da094a0b?auto=format&fit=crop&w=900&q=80", Lat = 38.572, Lng = 68.778 },
        new() { Id = "arena-fc", Name = "Arena Football", District = "И. Сомони", Landmark = "102 мкр", Address = "ул. Бехруз 21", Rating = 4.7, Reviews = 87, MinPrice = 300, Discount = 0, FreeTrial = true, Verified = true, Category = "Футбол", Age = "5–16 лет", AgeMin = 5, AgeMax = 16, Image = "https://images.unsplash.com/photo-1579952363873-27f3bade9f55?auto=format&fit=crop&w=900&q=80", Lat = 38.552, Lng = 68.821 },
        new() { Id = "art-house", Name = "Art House", District = "Шохмансур", Landmark = "Садбарг", Address = "ул. Айни 33", Rating = 4.9, Reviews = 63, MinPrice = 220, Discount = 20, FreeTrial = true, Verified = false, Category = "Рисование", Age = "3–14 лет", AgeMin = 3, AgeMax = 14, Image = "https://images.unsplash.com/photo-1513364776144-60967b0f800f?auto=format&fit=crop&w=900&q=80", Lat = 38.585, Lng = 68.755 },
        new() { Id = "nct-academy", Name = "NCT Academy", District = "Сино", Landmark = "91 мкр", Address = "ул. Турсунзаде 44", Rating = 4.8, Reviews = 112, MinPrice = 450, Discount = 10, FreeTrial = false, Verified = true, Category = "Подготовка к НЦТ", Age = "14–17 лет", AgeMin = 14, AgeMax = 17, Image = "https://images.unsplash.com/photo-1523050854058-8df90110c9f1?auto=format&fit=crop&w=900&q=80", Lat = 38.558, Lng = 68.800 },
        new() { Id = "aqua-stars", Name = "Aqua Stars", District = "Фирдавси", Landmark = "Зарафшон", Address = "ул. Н. Хусрав 9", Rating = 4.6, Reviews = 54, MinPrice = 320, Discount = 12, FreeTrial = true, Verified = true, Category = "Плавание", Age = "4–15 лет", AgeMin = 4, AgeMax = 15, Image = "https://images.unsplash.com/photo-1530137073520-4ea6e9f6b5d2?auto=format&fit=crop&w=900&q=80", Lat = 38.578, Lng = 68.768 }
    ];
}
