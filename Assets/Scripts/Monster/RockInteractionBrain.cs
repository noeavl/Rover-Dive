/// <summary>
/// Reglas puras de las acciones de La Roca frente al monstruo (S5-04, GDD 16.7). Sin GameObjects ni
/// tiempo: el efecto (expulsión, +Reacción, desactivación) vive en <see cref="LaRoca"/>.
/// </summary>
public static class RockInteractionBrain
{
    /// <summary>
    /// «Soltar frutos»: el monstruo debe estar dentro del Área circular de la roca y haber acumulado
    /// la Reacción mínima configurada (5 por defecto).
    /// </summary>
    public static bool ShouldReleaseFruit(bool monsterInside, int reactionToRock, RockInteractionConfig config)
    {
        return config != null
            && monsterInside
            && reactionToRock >= config.releaseMinReaction;
    }

    /// <summary>
    /// «Destrucción frutos»: el monstruo debe estar dentro del Área, la roca seguir activa y la
    /// acción destructiva habilitada (no en el perfil reducido del tutorial).
    /// </summary>
    public static bool ShouldDestroyFruit(bool monsterInside, bool rockEnabled, bool destructiveEnabled)
    {
        return monsterInside && rockEnabled && destructiveEnabled;
    }
}