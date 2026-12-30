// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Tests;

/// <summary>Schemas in the shape that the services of Melody give, copied by hand. The app has to understand them without knowing Melody.</summary>
internal static class MelodySchemas
{
    /// <summary>A setting of each kind.</summary>
    public const string All = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#", "title": "test.all", "x-jsonrpc-schema": true, "description": "Settings of each kind.", "type": "object",
          "properties": {
            "isOn": { "description": "Whether it does something.", "type": "boolean", "default": true },
            "mode": { "description": "How it does it.", "type": "string", "enum": ["Fast", "Slow"], "x-enum-descriptions": { "Fast": "In a hurry.", "Slow": "With care." }, "default": "Fast" },
            "count": { "description": "How often.", "type": "integer", "format": "int32", "minimum": 1, "maximum": 10, "default": 3 },
            "zone": { "description": "The time zone.", "type": ["string", "null"], "maxLength": 20, "default": null },
            "servers": { "description": "The servers.", "type": "array", "maxItems": 3, "items": { "type": "string", "minLength": 1 }, "default": [] },
            "account": { "description": "Whose password it is.", "type": ["string", "null"], "default": null },
            "password": { "description": "The password of the account.", "type": ["string", "null"], "minLength": 4, "default": null, "writeOnly": true, "x-secret": true, "x-belongs-to": ["account"] },
            "cards": {
              "description": "The cards.", "type": "object", "default": {},
              "additionalProperties": { "description": "A card.", "type": "object", "properties": { "address": { "description": "Its address.", "type": "string" } }, "required": ["address"], "additionalProperties": false }
            },
            "server": { "description": "The server of an earlier version.", "type": "string", "default": "", "deprecated": true, "x-replaced-by": "servers" }
          },
          "additionalProperties": false, "x-risk": "None"
        }
        """;

    /// <summary>The same without the password, so that it saves at once.</summary>
    public static string WithoutPassword { get; } = string.Join('\n', All.Split('\n').Where(static line => !line.Contains("x-secret", StringComparison.Ordinal)));

    /// <summary>The same for a group that can cut the connection.</summary>
    public static string Risky { get; } = All.Replace("\"x-risk\": \"None\"", "\"x-risk\": \"LosesConnection\"", StringComparison.Ordinal);

    /// <summary>Entries that have a password of their own.</summary>
    public const string Accounts = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#", "title": "test.all", "x-jsonrpc-schema": true, "description": "Accounts.", "type": "object",
          "properties": {
            "accounts": {
              "description": "The accounts.", "type": "object", "default": {},
              "additionalProperties": {
                "description": "An account.", "type": "object",
                "properties": {
                  "user": { "description": "Whose it is.", "type": "string" },
                  "token": { "description": "Its password.", "type": ["string", "null"], "default": null, "writeOnly": true, "x-secret": true, "x-belongs-to": ["user"] }
                },
                "required": ["user"], "additionalProperties": false
              }
            }
          },
          "additionalProperties": false, "x-risk": "None"
        }
        """;
}
