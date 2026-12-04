using System;
using System.IO;
using UnityEngine;
using XLua;

namespace ESportsClub.Configuration
{
    public static class LuaConfigLoader
    {
        // The caller must dispose the returned table before disposing the LuaEnv.
        public static LuaTable LoadTable(LuaEnv lua, TextAsset source, string tableName)
        {
            if (lua == null)
                throw new ArgumentNullException(nameof(lua));
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("A Lua config table name is required.", nameof(tableName));

            using var scope = lua.NewTable();
            lua.DoString(source.bytes, source.name, scope);
            return scope.Get<LuaTable>(tableName)
                ?? throw new InvalidDataException($"Lua config '{source.name}' does not define table '{tableName}'.");
        }
    }
}
