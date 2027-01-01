using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>
/// The whole database as JSON, to copy to another device (D24): every table with its rows, as stored. It reads back
/// only into the same <see cref="Database.SchemaVersion"/>. Tables and columns come from the database itself, so a
/// new one needs no change here.
/// </summary>
internal static class DatabaseText
{
    // Also marks the text as ours.
    private const string VersionKey = "mealy";

    public static string Write(Database db)
    {
        using var stream = new MemoryStream();
        // Relaxed: names stay readable instead of \u-escaped. The text never goes into HTML.
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var json = new Utf8JsonWriter(stream, options))
        {
            json.WriteStartObject();
            json.WriteNumber(VersionKey, Database.SchemaVersion);
            foreach (var table in Tables(db))
            {
                json.WriteStartArray(table);
                // rowid order, since the seeds and some lists rely on the order rows were added in
                db.Query($"SELECT * FROM {table} ORDER BY rowid", row =>
                {
                    WriteRow(json, row);
                    return true;
                });
                json.WriteEndArray();
            }

            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <exception cref="FormatException">Not a complete copy, or one from another schema version.</exception>
    public static JsonDocument Parse(string text)
    {
        JsonDocument? document = null;
        try
        {
            document = JsonDocument.Parse(text);
            var version = document.RootElement.GetProperty(VersionKey).GetInt32();
            if (version == Database.SchemaVersion)
                return document;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
                                      or FormatException)
        {
            document?.Dispose();
            throw new FormatException("The copied text is not a complete copy of Mealy's data.", e);
        }

        document.Dispose();
        throw new FormatException("The copy comes from another version of Mealy. Use the same version on both devices.");
    }

    /// <summary>Replaces every row with those of <paramref name="document"/>, or changes nothing.</summary>
    /// <exception cref="FormatException">The data is incomplete or breaks a rule of the database.</exception>
    public static void Load(Database db, JsonDocument document)
    {
        try
        {
            using var transaction = db.Connection.BeginTransaction();
            db.Execute("PRAGMA defer_foreign_keys = ON"); // checked on commit, so the table order doesn't matter
            var tables = Tables(db);
            foreach (var table in tables)
                db.Execute($"DELETE FROM {table}");
            foreach (var table in tables)
            {
                var columns = db.Query($"SELECT name FROM pragma_table_info('{table}')", r => r.GetString(0));
                var sql = $"INSERT INTO {table} ({string.Join(", ", columns)}) "
                    + $"VALUES ({string.Join(", ", columns.Select(c => $"${c}"))})";
                foreach (var row in document.RootElement.GetProperty(table).EnumerateArray())
                    db.Execute(sql, [.. columns.Select(c => ($"${c}", Value(row.GetProperty(c))))]);
            }

            // The one row the app can't do without.
            if (db.Query("SELECT id FROM settings", r => r.GetInt32(0)).Count == 0)
                throw new FormatException("There are no settings.");

            transaction.Commit();
        }
        catch (Exception e) when (e is SqliteException or InvalidOperationException or KeyNotFoundException
                                      or FormatException)
        {
            throw new FormatException($"The copied data is damaged: {e.Message}", e);
        }
    }

    private static List<string> Tables(Database db) => db.Query(
        "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY rowid",
        r => r.GetString(0));

    // The tables are STRICT and use only TEXT and INTEGER.
    private static void WriteRow(Utf8JsonWriter json, SqliteDataReader row)
    {
        json.WriteStartObject();
        for (var i = 0; i < row.FieldCount; i++)
        {
            var name = row.GetName(i);
            switch (row.GetValue(i))
            {
                case DBNull: json.WriteNull(name); break;
                case long number: json.WriteNumber(name, number); break;
                case string text: json.WriteString(name, text); break;
                case var other: throw new NotSupportedException($"{name} is a {other.GetType()}");
            }
        }

        json.WriteEndObject();
    }

    private static object? Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.Number => value.GetInt64(),
        _ => value.GetString(), // throws for anything but text
    };
}
