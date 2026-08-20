using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ArtInspector.DataSync
{
    /// <summary>
    /// 스냅샷 JSON ↔ SQLite 변환기.
    ///
    /// Unity 에디터가 에셋을 JSON으로 뱉어 놓으면 이쪽이 DB를 만들고,
    /// 반대로 DB를 고쳐 놓으면 이쪽이 JSON으로 되돌려 에디터가 에셋에 반영한다.
    /// Unity에 SQLite 네이티브 플러그인을 넣지 않으려고 밖으로 뺐다.
    /// </summary>
    static class Program
    {
        const string DefaultJson = "Database/data.json";
        const string DefaultDb = "Database/artinspector.db";
        const string DefaultSchemaDump = "Database/schema.sql";

        static int Main(string[] args)
        {
            try
            {
                string command = args.Length > 0 ? args[0] : "help";

                switch (command)
                {
                    case "to-db":
                        return ToDatabase(
                            Arg(args, 1, DefaultJson),
                            Arg(args, 2, DefaultDb));

                    case "to-json":
                        return ToJson(
                            Arg(args, 1, DefaultDb),
                            Arg(args, 2, DefaultJson));

                    default:
                        PrintUsage();
                        return command == "help" ? 0 : 1;
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"실패: {e.Message}");
                return 1;
            }
        }

        static string Arg(string[] args, int index, string fallback)
            => args.Length > index ? args[index] : fallback;

        static void PrintUsage()
        {
            Console.WriteLine(@"데이터 에셋 ↔ SQLite 변환기

  dotnet run -- to-db   [스냅샷.json] [출력.db]    JSON을 DB로
  dotnet run -- to-json [입력.db] [스냅샷.json]    DB를 JSON으로

경로를 생략하면 현재 폴더 기준 Database/data.json 과 Database/artinspector.db 를 쓴다.
보통은 Unity 상단 메뉴 ArtInspector/데이터베이스 에서 자동으로 불린다.");
        }

        // ---------- JSON → DB ----------

        static int ToDatabase(string jsonPath, string dbPath)
        {
            if (!File.Exists(jsonPath))
            {
                Console.Error.WriteLine($"스냅샷이 없다: {jsonPath}");
                return 1;
            }

            var snapshot = JsonSerializer.Deserialize<DataSnapshot>(
                File.ReadAllText(jsonPath), JsonOptions);

            EnsureDirectory(dbPath);

            // DB는 매번 새로 만든다. 에셋이 원본이므로 DB에만 남은 찌꺼기를 끌고 갈 이유가 없다.
            if (File.Exists(dbPath)) File.Delete(dbPath);

            using var connection = Open(dbPath);
            Execute(connection, Schema.Sql);

            using (var transaction = connection.BeginTransaction())
            {
                WriteMeta(connection, "schema_version", snapshot.schemaVersion.ToString(CultureInfo.InvariantCulture));
                WriteMeta(connection, "exported_at", snapshot.exportedAt ?? "");

                foreach (var tell in snapshot.tells) InsertTell(connection, tell);
                foreach (var artwork in snapshot.baseArtworks) InsertBaseArtwork(connection, artwork);
                foreach (var day in snapshot.days) InsertDay(connection, day);

                transaction.Commit();
            }

            WriteSchemaDump(dbPath);

            Console.WriteLine(
                $"DB 생성: {dbPath} — 특성 {snapshot.tells.Length} / 베이스 {snapshot.baseArtworks.Length} / Day {snapshot.days.Length}");
            return 0;
        }

        static void InsertTell(SqliteConnection connection, TellRow tell)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO tell (asset_name, id, display_name, description,
                  overlay_guid, overlay_local_id, overlay_path, anchor_x, anchor_y)
VALUES ($asset_name, $id, $display_name, $description,
        $overlay_guid, $overlay_local_id, $overlay_path, $anchor_x, $anchor_y);";

            command.Parameters.AddWithValue("$asset_name", tell.assetName ?? "");
            command.Parameters.AddWithValue("$id", tell.id ?? "");
            command.Parameters.AddWithValue("$display_name", tell.displayName ?? "");
            command.Parameters.AddWithValue("$description", tell.description ?? "");
            command.Parameters.AddWithValue("$overlay_guid", tell.overlayGuid ?? "");
            command.Parameters.AddWithValue("$overlay_local_id", tell.overlayLocalId);
            command.Parameters.AddWithValue("$overlay_path", tell.overlayPath ?? "");
            command.Parameters.AddWithValue("$anchor_x", Real(tell.anchorX));
            command.Parameters.AddWithValue("$anchor_y", Real(tell.anchorY));
            command.ExecuteNonQuery();
        }

        static void InsertBaseArtwork(SqliteConnection connection, BaseArtworkRow artwork)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO base_artwork (asset_name, id, title, style, artwork_guid, artwork_local_id, artwork_path)
VALUES ($asset_name, $id, $title, $style, $artwork_guid, $artwork_local_id, $artwork_path);";

            command.Parameters.AddWithValue("$asset_name", artwork.assetName ?? "");
            command.Parameters.AddWithValue("$id", artwork.id ?? "");
            command.Parameters.AddWithValue("$title", artwork.title ?? "");
            command.Parameters.AddWithValue("$style", artwork.style ?? "");
            command.Parameters.AddWithValue("$artwork_guid", artwork.artworkGuid ?? "");
            command.Parameters.AddWithValue("$artwork_local_id", artwork.artworkLocalId);
            command.Parameters.AddWithValue("$artwork_path", artwork.artworkPath ?? "");
            command.ExecuteNonQuery();
        }

        static void InsertDay(SqliteConnection connection, DayConfigRow day)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO day_config (day_number, asset_name, quota, time_limit_seconds, fake_ratio,
                        tell_count_min, tell_count_max, tell_strength_min, tell_strength_max)
VALUES ($day_number, $asset_name, $quota, $time_limit_seconds, $fake_ratio,
        $tell_count_min, $tell_count_max, $tell_strength_min, $tell_strength_max);";

            command.Parameters.AddWithValue("$day_number", day.dayNumber);
            command.Parameters.AddWithValue("$asset_name", day.assetName ?? "");
            command.Parameters.AddWithValue("$quota", day.quota);
            command.Parameters.AddWithValue("$time_limit_seconds", Real(day.timeLimitSeconds));
            command.Parameters.AddWithValue("$fake_ratio", Real(day.fakeRatio));
            command.Parameters.AddWithValue("$tell_count_min", day.tellCountMin);
            command.Parameters.AddWithValue("$tell_count_max", day.tellCountMax);
            command.Parameters.AddWithValue("$tell_strength_min", Real(day.tellStrengthMin));
            command.Parameters.AddWithValue("$tell_strength_max", Real(day.tellStrengthMax));
            command.ExecuteNonQuery();
        }

        static void WriteMeta(SqliteConnection connection, string key, string value)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT OR REPLACE INTO meta (key, value) VALUES ($key, $value);";
            command.Parameters.AddWithValue("$key", key);
            command.Parameters.AddWithValue("$value", value);
            command.ExecuteNonQuery();
        }

        /// <summary>스키마를 텍스트로도 남긴다. DB 파일은 git에 안 올리므로 이쪽이 리뷰 대상이 된다.</summary>
        static void WriteSchemaDump(string dbPath)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(dbPath));
            string path = folder == null
                ? DefaultSchemaDump
                : Path.Combine(folder, Path.GetFileName(DefaultSchemaDump));

            File.WriteAllText(path,
                "-- Tools/DataSync 가 생성한다. 직접 고치지 말고 Schema.cs 를 고칠 것.\n" + Schema.Sql.TrimStart());
        }

        // ---------- DB → JSON ----------

        static int ToJson(string dbPath, string jsonPath)
        {
            if (!File.Exists(dbPath))
            {
                Console.Error.WriteLine($"DB가 없다: {dbPath}");
                return 1;
            }

            using var connection = Open(dbPath);

            var snapshot = new DataSnapshot
            {
                schemaVersion = ReadSchemaVersion(connection),
                exportedAt = ReadMeta(connection, "exported_at"),
                tells = ReadTells(connection).ToArray(),
                baseArtworks = ReadBaseArtworks(connection).ToArray(),
                days = ReadDays(connection).ToArray(),
            };

            if (snapshot.schemaVersion != DataSnapshot.CurrentSchemaVersion)
                Console.Error.WriteLine(
                    $"경고: DB 스키마 버전이 {snapshot.schemaVersion}, 도구는 {DataSnapshot.CurrentSchemaVersion}. " +
                    "에셋에서 DB를 다시 내보내는 편이 안전하다.");

            EnsureDirectory(jsonPath);
            File.WriteAllText(jsonPath, JsonSerializer.Serialize(snapshot, JsonOptions));

            Console.WriteLine(
                $"스냅샷 생성: {jsonPath} — 특성 {snapshot.tells.Length} / 베이스 {snapshot.baseArtworks.Length} / Day {snapshot.days.Length}");
            return 0;
        }

        static List<TellRow> ReadTells(SqliteConnection connection)
        {
            var rows = new List<TellRow>();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT asset_name, id, display_name, description,
       overlay_guid, overlay_local_id, overlay_path, anchor_x, anchor_y
FROM tell ORDER BY asset_name;";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new TellRow
                {
                    assetName = reader.GetString(0),
                    id = reader.GetString(1),
                    displayName = reader.GetString(2),
                    description = reader.GetString(3),
                    overlayGuid = reader.GetString(4),
                    overlayLocalId = reader.GetInt64(5),
                    overlayPath = reader.GetString(6),
                    anchorX = reader.GetFloat(7),
                    anchorY = reader.GetFloat(8),
                });
            }

            return rows;
        }

        static List<BaseArtworkRow> ReadBaseArtworks(SqliteConnection connection)
        {
            var rows = new List<BaseArtworkRow>();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT asset_name, id, title, style, artwork_guid, artwork_local_id, artwork_path
FROM base_artwork ORDER BY asset_name;";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new BaseArtworkRow
                {
                    assetName = reader.GetString(0),
                    id = reader.GetString(1),
                    title = reader.GetString(2),
                    style = reader.GetString(3),
                    artworkGuid = reader.GetString(4),
                    artworkLocalId = reader.GetInt64(5),
                    artworkPath = reader.GetString(6),
                });
            }

            return rows;
        }

        static List<DayConfigRow> ReadDays(SqliteConnection connection)
        {
            var rows = new List<DayConfigRow>();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT day_number, asset_name, quota, time_limit_seconds, fake_ratio,
       tell_count_min, tell_count_max, tell_strength_min, tell_strength_max
FROM day_config ORDER BY day_number;";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new DayConfigRow
                {
                    dayNumber = reader.GetInt32(0),
                    assetName = reader.GetString(1),
                    quota = reader.GetInt32(2),
                    timeLimitSeconds = reader.GetFloat(3),
                    fakeRatio = reader.GetFloat(4),
                    tellCountMin = reader.GetInt32(5),
                    tellCountMax = reader.GetInt32(6),
                    tellStrengthMin = reader.GetFloat(7),
                    tellStrengthMax = reader.GetFloat(8),
                });
            }

            return rows;
        }

        static int ReadSchemaVersion(SqliteConnection connection)
            => int.TryParse(ReadMeta(connection, "schema_version"), out int version)
                ? version
                : DataSnapshot.CurrentSchemaVersion;

        static string ReadMeta(SqliteConnection connection, string key)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM meta WHERE key = $key;";
            command.Parameters.AddWithValue("$key", key);

            return command.ExecuteScalar() as string ?? "";
        }

        // ---------- 공통 ----------

        static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            IncludeFields = true,        // DTO가 필드라서 필수. Unity JsonUtility와 형식을 맞춘다
            WriteIndented = true,
        };

        /// <summary>
        /// float를 REAL로 넣을 때 0.9가 0.899999976158142로 보이는 걸 막는다.
        /// 기획이 DB를 직접 들여다볼 것이므로 눈에 보이는 값이 곧 수치여야 한다.
        /// </summary>
        static double Real(float value) => Math.Round((double)value, 6);

        static SqliteConnection Open(string dbPath)
        {
            var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();
            return connection;
        }

        static void Execute(SqliteConnection connection, string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        static void EnsureDirectory(string filePath)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        }
    }
}
