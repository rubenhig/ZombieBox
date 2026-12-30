using System;

/// <summary>
/// Un logro: algo que contar, no un contador que llenar. Quien lo tiene puede llevar su nombre como
/// título, y algunos dan además un rastro para las balas. Nada de esto da ventaja.
/// Para añadir uno se pone al final, porque por la red viaja su posición, y se concede desde Feats o el modo.
/// </summary>
public record Achievement(string Id, string Title, string Description)
{
    public static readonly Achievement[] All =
    {
        new("first_blood", "Primera sangre", "Consigue la primera baja de una partida"),
        new("last_heart", "Por los pelos", "Elimina a alguien con un solo corazón"),
        new("far", "Desde lejos", "Elimina a alguien que está casi fuera de la pantalla"),
        new("barrel", "Bricolaje", "Elimina a alguien con un bidón"),
        new("streak", "Imparable", "Cinco bajas sin morir"),
        new("round", "El último", "Gana una ronda de Último en pie"),
        new("clean_hands", "Manos limpias", "Gana una ronda sin eliminar a nadie"),
        new("untouched", "Intocable", "Gana una ronda sin un rasguño"),
        new("wave5", "Calentamiento", "Supera la oleada 5"),
        new("wave10", "Veterano", "Supera la oleada 10"),
        new("wave20", "Leyenda", "Supera la oleada 20"),
        new("rescue", "Nadie se queda atrás", "Reanima a un compañero"),
        new("martyr", "Tú habrías hecho lo mismo", "Reanima a alguien con tu último corazón"),
        new("no_potato", "No era para mí", "Que explote la patata sin haberla tenido"),
        new("bomb", "Bomba humana", "Llévate por delante a cinco zombies con la patata"),
        new("zone", "Hasta el final", "Completa una zona de sacrificio desde dentro"),
        new("magnet", "Venid a por mí", "Aguanta de pie todo el imán"),
        new("dark", "A ciegas", "Supera una oleada a oscuras sin que caiga nadie"),
    };

    public static int IndexOf(string id) => Array.FindIndex(All, a => a.Id == id);
}
