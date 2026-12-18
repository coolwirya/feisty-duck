using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using FeistyDuck.Platform;
using FeistyDuck.Vision;
using Microsoft.Data.Sqlite;

namespace FeistyDuck.Identity;

/// <param name="IsFriend">false = an owner (the duck guards for them, never bothers them); true = a friend (greeted by name).</param>
public sealed record Person(long Id, string Name, int TemplateCount, DateTime CreatedUtc, bool IsFriend);

/// <summary>
/// SQLite store of registered people (owners and friends): %LocalAppData%\FeistyDuck\faces.db.
/// Only numeric face templates (128 floats each) are stored - never photos.
/// </summary>
public sealed class FaceStore
{
    public static string DatabasePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FeistyDuck", "faces.db");

    readonly object _gate = new();
    List<(long PersonId, string Name, float[] Template, bool IsFriend)> _templates = new();

    public event Action? Changed;

    public FaceStore()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        using var db = Open();
        Exec(db, """
            CREATE TABLE IF NOT EXISTS people (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                name        TEXT    NOT NULL,
                created_utc TEXT    NOT NULL
            );
            CREATE TABLE IF NOT EXISTS face_templates (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                person_id   INTEGER NOT NULL REFERENCES people(id) ON DELETE CASCADE,
                template    BLOB    NOT NULL,
                yaw         REAL,
                pitch       REAL,
                created_utc TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_face_templates_person ON face_templates(person_id);
            """);
        // v1.1: people can be owners (default) or friends. Older databases get the column added.
        try { Exec(db, "ALTER TABLE people ADD COLUMN role TEXT NOT NULL DEFAULT 'owner'"); }
        catch (SqliteException) { /* already there */ }
        Reload();
    }

    /// <summary>Anyone registered (owner or friend): recognition is needed.</summary>
    public bool HasTemplates
    {
        get { lock (_gate) return _templates.Count > 0; }
    }

    /// <summary>At least one OWNER is registered (the duck has a boss to guard for).</summary>
    public bool HasOwners
    {
        get { lock (_gate) return _templates.Exists(t => !t.IsFriend); }
    }

    /// <summary>Is this registered name a friend (not an owner)?</summary>
    public bool IsFriend(string? name)
    {
        if (name == null) return false;
        lock (_gate) return _templates.Exists(t => t.IsFriend && t.Name == name);
    }

    public IReadOnlyList<Person> People()
    {
        var list = new List<Person>();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.name, p.created_utc, COUNT(t.id), p.role
            FROM people p LEFT JOIN face_templates t ON t.person_id = p.id
            GROUP BY p.id ORDER BY p.name COLLATE NOCASE
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Person(r.GetInt64(0), r.GetString(1), r.GetInt32(3),
                DateTime.Parse(r.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), r.GetString(4) == "friend"));
        }
        return list;
    }

    public long AddPerson(string name, IReadOnlyList<(float[] Template, float Yaw, float Pitch)> samples, bool isFriend = false)
    {
        long id;
        using (var db = Open())
        using (var tx = db.BeginTransaction())
        {
            string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO people(name, created_utc, role) VALUES ($name, $now, $role); SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("$name", name.Trim());
                cmd.Parameters.AddWithValue("$role", isFriend ? "friend" : "owner");
                cmd.Parameters.AddWithValue("$now", now);
                id = (long)cmd.ExecuteScalar()!;
            }
            using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO face_templates(person_id, template, yaw, pitch, created_utc) VALUES ($p, $t, $y, $pi, $now)";
                var pP = cmd.Parameters.Add("$p", SqliteType.Integer);
                var pT = cmd.Parameters.Add("$t", SqliteType.Blob);
                var pY = cmd.Parameters.Add("$y", SqliteType.Real);
                var pPi = cmd.Parameters.Add("$pi", SqliteType.Real);
                cmd.Parameters.AddWithValue("$now", now);
                foreach (var s in samples)
                {
                    pP.Value = id;
                    pT.Value = MemoryMarshal.AsBytes(s.Template.AsSpan()).ToArray();
                    pY.Value = (double)s.Yaw;
                    pPi.Value = (double)s.Pitch;
                    cmd.ExecuteNonQuery();
                }
            }
            tx.Commit();
        }
        Reload();
        Log.Info($"Registered {(isFriend ? "friend" : "owner")} #{id} with {samples.Count} templates");
        return id;
    }

    public void DeletePerson(long id)
    {
        using (var db = Open())
        {
            Exec(db, "DELETE FROM face_templates WHERE person_id = $id; DELETE FROM people WHERE id = $id;", ("$id", id));
        }
        Reload();
    }

    /// <summary>Best matching registered person for a template (cosine similarity, higher = more alike).</summary>
    public (string? Name, float Similarity) Match(float[] template)
    {
        lock (_gate)
        {
            string? best = null;
            float bestSim = -1;
            foreach (var t in _templates)
            {
                float s = SFaceRecognizer.Similarity(template, t.Template);
                if (s > bestSim)
                {
                    bestSim = s;
                    best = t.Name;
                }
            }
            return (best, bestSim);
        }
    }

    void Reload()
    {
        var list = new List<(long, string, float[], bool)>();
        using (var db = Open())
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "SELECT p.id, p.name, t.template, p.role FROM face_templates t JOIN people p ON p.id = t.person_id";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var bytes = (byte[])r.GetValue(2);
                list.Add((r.GetInt64(0), r.GetString(1), MemoryMarshal.Cast<byte, float>(bytes).ToArray(), r.GetString(3) == "friend"));
            }
        }
        lock (_gate) _templates = list;
        Changed?.Invoke();
    }

    static SqliteConnection Open()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ToString());
        db.Open();
        return db;
    }

    static void Exec(SqliteConnection db, string sql, params (string Name, object Value)[] args)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        cmd.ExecuteNonQuery();
    }
}
