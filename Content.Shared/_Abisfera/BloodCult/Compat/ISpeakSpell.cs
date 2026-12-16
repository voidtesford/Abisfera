// SPDX-License-Identifier: AGPL-3.0-or-later
// Minimal stand-in for Finster/EE Content.Shared.Magic.ISpeakSpell
using Content.Shared.Chat;

namespace Content.Shared._Abisfera.BloodCult.Compat;

public interface ISpeakSpell
{
    string? Speech { get; set; }
    InGameICChatType ChatType { get; }
}

