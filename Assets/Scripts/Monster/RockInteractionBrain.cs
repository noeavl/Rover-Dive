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
    /// «Destrucción frutos»: el monstruo debe estar dentro del Área, la roca seguir activa, la acción
    /// destructiva habilitada (no en el perfil reducido) <b>y</b> haber acumulado la Reacción mínima hacia
    /// esta roca (<see cref="RockInteractionConfig.destroyMinReaction"/>). Sin ese umbral, con el monstruo
    /// dentro del Área de 120 m desde el arranque —que cubre casi todo el mapa— la roca se destruía sola en
    /// el primer <see cref="LaRoca.Tick"/> y sonaba el golpe al iniciar el nivel.
    /// </summary>
    public static bool ShouldDestroyFruit(
        bool monsterInside,
        bool rockEnabled,
        bool destructiveEnabled,
        int reactionToRock,
        RockInteractionConfig config)
    {
        return config != null
            && monsterInside
            && rockEnabled
            && destructiveEnabled
            && reactionToRock >= config.destroyMinReaction;
    }
}