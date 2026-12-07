using DesktopWeatherFX.Models;

namespace DesktopWeatherFX.Core;

public static class EffectCatalog
{
    public static readonly IReadOnlyList<EffectDefinition> All = new[]
    {
        new EffectDefinition("snow","Снегопад","Зима",ParticleKind.Snow),
        new EffectDefinition("heavy_snow","Сильный снегопад","Зима",ParticleKind.Snow),
        new EffectDefinition("blizzard","Метель","Зима",ParticleKind.Snow),
        new EffectDefinition("gust_snow","Порывы ветра со снегом","Зима",ParticleKind.Snow),
        new EffectDefinition("snow_accumulation","Накопление снега","Зима",ParticleKind.Snow),
        new EffectDefinition("snowdrifts","Сугробы","Зима",ParticleKind.Snow),
        new EffectDefinition("snowballs","Снежки","Зима",ParticleKind.Snowball),
        new EffectDefinition("snowmen","Снеговики","Зима",ParticleKind.Snowball),
        new EffectDefinition("frost","Иней","Зима",ParticleKind.Frost),
        new EffectDefinition("freezing_drops","Замерзающие капли","Зима",ParticleKind.Drop),
        new EffectDefinition("ice_patterns","Ледяные узоры","Зима",ParticleKind.Frost),

        new EffectDefinition("sakura","Цветение сакуры","Весна",ParticleKind.Petal),
        new EffectDefinition("petals","Падающие лепестки","Весна",ParticleKind.Petal),
        new EffectDefinition("pollen_spring","Весенняя пыльца","Весна",ParticleKind.Dust),
        new EffectDefinition("dandelion","Пух одуванчиков","Весна",ParticleKind.Dust),
        new EffectDefinition("spring_drizzle","Весенняя морось","Весна",ParticleKind.Rain),
        new EffectDefinition("dew","Роса","Весна",ParticleKind.Drop),
        new EffectDefinition("spring_breeze","Весенний ветерок","Весна",ParticleKind.Wind),

        new EffectDefinition("sun_dust","Пыль в солнечных лучах","Лето",ParticleKind.Dust),
        new EffectDefinition("cottonwood","Тополиный пух","Лето",ParticleKind.Petal),
        new EffectDefinition("pollen_summer","Летняя пыльца","Лето",ParticleKind.Dust),
        new EffectDefinition("insects","Летающие насекомые","Лето",ParticleKind.Insect),
        new EffectDefinition("fireflies","Светлячки","Лето",ParticleKind.Glow),
        new EffectDefinition("heat_shimmer","Марево жары","Лето",ParticleKind.Heat),
        new EffectDefinition("summer_breeze","Летний ветерок","Лето",ParticleKind.Wind),

        new EffectDefinition("leaves","Падающие листья","Осень",ParticleKind.Leaf),
        new EffectDefinition("colorful_leaves","Разноцветные листья","Осень",ParticleKind.Leaf),
        new EffectDefinition("gust_wind","Порывы ветра","Осень",ParticleKind.Wind),
        new EffectDefinition("leaf_piles","Кучи листьев","Осень",ParticleKind.Leaf),
        new EffectDefinition("drizzle","Мелкий дождь","Осень",ParticleKind.Rain),
        new EffectDefinition("autumn_fog","Осенний туман","Осень",ParticleKind.Mist),

        new EffectDefinition("rain","Дождь","Общие",ParticleKind.Rain),
        new EffectDefinition("downpour","Ливень","Общие",ParticleKind.Rain),
        new EffectDefinition("thunderstorm","Гроза","Общие",ParticleKind.Rain),
        new EffectDefinition("lightning","Молнии","Общие",ParticleKind.Heat),
        new EffectDefinition("fog","Туман","Общие",ParticleKind.Mist),
        new EffectDefinition("water_drops","Капли воды","Общие",ParticleKind.Drop),
        new EffectDefinition("streaming_drops","Стекающие капли","Общие",ParticleKind.Drop),
        new EffectDefinition("puddles","Лужи","Общие",ParticleKind.Drop),
        new EffectDefinition("condensation","Конденсат","Общие",ParticleKind.Drop),
        new EffectDefinition("wind","Ветер","Общие",ParticleKind.Wind)
    };

    public static EffectDefinition Get(string id) => All.First(x => x.Id == id);
}
