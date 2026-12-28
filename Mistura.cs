using AmongUs.GameOptions;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace Mistura;

[BepInPlugin("krav.mistura", "Mistura", "0.1.0")]
public class MisturaPlugin : BasePlugin
{
    // Funcao de impostor escolhida (null = mistura desligada)
    public static RoleTypes? Escolha;

    public override void Load() => new Harmony("krav.mistura").PatchAll();

    // So funciona para o dono de uma sala PRIVADA
    public static bool Liberado() =>
        AmongUsClient.Instance != null &&
        AmongUsClient.Instance.AmHost &&
        !AmongUsClient.Instance.IsGamePublic;
}

// Comando no chat da sala: /mistura tripulante espectro
[HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
public static class ComandoPatch
{
    public static bool Prefix(ChatController __instance)
    {
        var texto = __instance.freeChatField.Text.Trim().ToLower();
        if (!texto.StartsWith("/mistura")) return true;

        __instance.freeChatField.Clear(); // ninguem ve o comando
        if (!MisturaPlugin.Liberado()) return false;

        RoleTypes? papel = null;
        var p = texto.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 3 && p[1] == "tripulante")
        {
            papel = p[2] switch
            {
                "espectro" => RoleTypes.Phantom,
                "vibora" or "víbora" => RoleTypes.Viper,
                "metamorfo" => RoleTypes.Shapeshifter,
                "impostor" => RoleTypes.Impostor,
                _ => null
            };
        }

        MisturaPlugin.Escolha = papel;
        var aviso = papel == null
            ? "Mistura desligada. Use: /mistura tripulante espectro|vibora|metamorfo|impostor"
            : $"Mistura ligada: tripulante + {p[2]}. F1 scan, F2 escudo, F3 lixo, F4 armas.";
        __instance.AddChat(PlayerControl.LocalPlayer, aviso); // aparece so pra voce
        return false;
    }
}

// Depois do sorteio, troca de lugar com um impostor sorteado
[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
public static class SorteioPatch
{
    public static void Postfix()
    {
        if (MisturaPlugin.Escolha == null || !MisturaPlugin.Liberado()) return;
        var eu = PlayerControl.LocalPlayer;

        if (!eu.Data.Role.IsImpostor)
        {
            foreach (var outro in PlayerControl.AllPlayerControls)
            {
                if (outro == eu || !outro.Data.Role.IsImpostor) continue;
                outro.RpcSetRole(RoleTypes.Crewmate, true);
                break;
            }
        }
        eu.RpcSetRole(MisturaPlugin.Escolha.Value, true);
    }
}

// Tarefa visual falsa: faz a animacao mesmo sendo impostor
[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
public static class VisualPatch
{
    private static bool scan;

    public static void Postfix()
    {
        if (MisturaPlugin.Escolha == null || !MisturaPlugin.Liberado()) return;
        var eu = PlayerControl.LocalPlayer;
        if (eu == null || ShipStatus.Instance == null) { scan = false; return; }

        if (Input.GetKeyDown(KeyCode.F1)) { scan = !scan; eu.RpcSetScanner(scan); }
        if (Input.GetKeyDown(KeyCode.F2)) eu.RpcPlayAnimation((byte)TaskTypes.PrimeShields);
        if (Input.GetKeyDown(KeyCode.F3)) eu.RpcPlayAnimation((byte)TaskTypes.EmptyGarbage);
        if (Input.GetKeyDown(KeyCode.F4)) eu.RpcPlayAnimation((byte)TaskTypes.ClearAsteroids);
    }
}
