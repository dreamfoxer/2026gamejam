using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ArtInspector.Data;
using ArtInspector.DataSync;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ArtInspector.EditorTools
{
    /// <summary>
    /// 데이터 에셋 ↔ SQLite 양방향 동기화.
    ///
    /// 게임은 지금까지처럼 ScriptableObject를 읽는다. DB는 <b>수치를 SQL로 들여다보고 고치기 위한
    /// 또 하나의 창구</b>다. 그래서 Unity에 SQLite 네이티브 플러그인을 넣지 않는다 —
    /// 플랫폼이 아직 미정인데 WebGL에서 네이티브 SQLite는 아예 못 쓰기 때문이다.
    ///
    /// 실제 DB 입출력은 리포의 <c>Tools/DataSync</c> (dotnet)가 맡고,
    /// 이 스크립트는 에셋 ↔ 스냅샷 JSON 사이만 담당한다.
    ///
    /// dotnet이 없거나 Tools 폴더를 못 찾아도 <b>JSON까지는 항상 만들어진다.</b>
    /// 그 경우 콘솔에 찍힌 명령을 직접 실행하면 된다.
    /// </summary>
    public static class DataDatabaseSync
    {
        const string DatabaseFolder = "Database";
        const string SnapshotFileName = "data.json";
        const string DatabaseFileName = "artinspector.db";

        /// <summary>Tools/DataSync를 자동으로 못 찾았을 때 사용자가 지정한 경로를 기억해 둔다.</summary>
        const string ProjectPathPrefKey = "ArtInspector.DataSyncProjectPath";

        [MenuItem("ArtInspector/데이터베이스/에셋 → DB 내보내기", priority = 20)]
        public static void ExportToDatabase()
        {
            var snapshot = BuildSnapshot();
            string snapshotPath = SnapshotPath;

            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath));
            File.WriteAllText(snapshotPath, JsonUtility.ToJson(snapshot, true));

            Debug.Log($"[DataSync] 스냅샷 작성 — 특성 {snapshot.tells.Length} / " +
                      $"베이스 {snapshot.baseArtworks.Length} / Day {snapshot.days.Length}\n{snapshotPath}");

            if (RunConverter("to-db", snapshotPath, DatabasePath))
                Debug.Log($"[DataSync] DB 갱신 완료 — {DatabasePath}");
        }

        [MenuItem("ArtInspector/데이터베이스/DB → 에셋 가져오기", priority = 21)]
        public static void ImportFromDatabase()
        {
            if (!File.Exists(DatabasePath))
            {
                Debug.LogError($"[DataSync] DB가 없다: {DatabasePath}\n" +
                               "먼저 ArtInspector/데이터베이스/에셋 → DB 내보내기 를 실행할 것.");
                return;
            }

            if (!RunConverter("to-json", DatabasePath, SnapshotPath)) return;

            var snapshot = JsonUtility.FromJson<DataSnapshot>(File.ReadAllText(SnapshotPath));
            if (snapshot == null)
            {
                Debug.LogError($"[DataSync] 스냅샷을 읽지 못했다: {SnapshotPath}");
                return;
            }

            if (snapshot.schemaVersion != DataSnapshot.CurrentSchemaVersion)
                Debug.LogWarning($"[DataSync] 스키마 버전이 다르다 (DB {snapshot.schemaVersion} / " +
                                 $"코드 {DataSnapshot.CurrentSchemaVersion}). 값이 누락될 수 있다.");

            ApplySnapshot(snapshot);
        }

        [MenuItem("ArtInspector/데이터베이스/Database 폴더 열기", priority = 22)]
        public static void RevealDatabaseFolder()
        {
            string folder = Path.Combine(ProjectRoot, DatabaseFolder);
            Directory.CreateDirectory(folder);
            EditorUtility.RevealInFinder(folder);
        }

        // ---------- 에셋 → 스냅샷 ----------

        static DataSnapshot BuildSnapshot()
        {
            // 정렬해서 내보낸다. 순서가 흔들리면 git diff가 매번 통째로 바뀐다.
            return new DataSnapshot
            {
                schemaVersion = DataSnapshot.CurrentSchemaVersion,
                exportedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),

                tells = ArtInspectorDataBootstrap.LoadAll<TellData>()
                    .OrderBy(t => t.name, StringComparer.Ordinal)
                    .Select(ToRow)
                    .ToArray(),

                baseArtworks = ArtInspectorDataBootstrap.LoadAll<BaseArtworkData>()
                    .OrderBy(b => b.name, StringComparer.Ordinal)
                    .Select(ToRow)
                    .ToArray(),

                days = ArtInspectorDataBootstrap.LoadAll<DayConfig>()
                    .OrderBy(d => d.dayNumber)
                    .Select(ToRow)
                    .ToArray(),
            };
        }

        static TellRow ToRow(TellData tell)
        {
            CaptureReference(tell.overlay, out string guid, out long localId, out string path);

            return new TellRow
            {
                assetName = tell.name,
                id = tell.Id,
                displayName = tell.displayName ?? "",
                description = tell.description ?? "",
                overlayGuid = guid,
                overlayLocalId = localId,
                overlayPath = path,
                anchorX = tell.anchoredPosition.x,
                anchorY = tell.anchoredPosition.y,
            };
        }

        static BaseArtworkRow ToRow(BaseArtworkData artwork)
        {
            CaptureReference(artwork.artwork, out string guid, out long localId, out string path);

            return new BaseArtworkRow
            {
                assetName = artwork.name,
                id = string.IsNullOrEmpty(artwork.id) ? artwork.name : artwork.id,
                title = artwork.title ?? "",
                style = artwork.style ?? "",
                artworkGuid = guid,
                artworkLocalId = localId,
                artworkPath = path,
            };
        }

        static DayConfigRow ToRow(DayConfig day) => new DayConfigRow
        {
            dayNumber = day.dayNumber,
            assetName = day.name,
            quota = day.quota,
            timeLimitSeconds = day.timeLimitSeconds,
            fakeRatio = day.fakeRatio,
            tellCountMin = day.tellCountRange.x,
            tellCountMax = day.tellCountRange.y,
            tellStrengthMin = day.tellStrengthRange.x,
            tellStrengthMax = day.tellStrengthRange.y,
        };

        // ---------- 스냅샷 → 에셋 ----------

        static void ApplySnapshot(DataSnapshot snapshot)
        {
            int changed = 0, created = 0;

            var tells = Index(ArtInspectorDataBootstrap.LoadAll<TellData>());
            foreach (var row in snapshot.tells)
            {
                var asset = Resolve(tells, row.assetName, ArtInspectorDataBootstrap.TellFolder, ref created);
                if (asset == null) continue;

                asset.id = row.id;
                asset.displayName = row.displayName;
                asset.description = row.description;
                asset.overlay = ResolveReference<Sprite>(row.overlayGuid, row.overlayLocalId);
                asset.anchoredPosition = new Vector2(row.anchorX, row.anchorY);

                EditorUtility.SetDirty(asset);
                changed++;
            }

            var artworks = Index(ArtInspectorDataBootstrap.LoadAll<BaseArtworkData>());
            foreach (var row in snapshot.baseArtworks)
            {
                var asset = Resolve(artworks, row.assetName, ArtInspectorDataBootstrap.BaseFolder, ref created);
                if (asset == null) continue;

                asset.id = row.id;
                asset.title = row.title;
                asset.style = row.style;
                asset.artwork = ResolveReference<Sprite>(row.artworkGuid, row.artworkLocalId);

                EditorUtility.SetDirty(asset);
                changed++;
            }

            var days = Index(ArtInspectorDataBootstrap.LoadAll<DayConfig>());
            foreach (var row in snapshot.days)
            {
                var asset = Resolve(days, row.assetName, ArtInspectorDataBootstrap.DayFolder, ref created);
                if (asset == null) continue;

                asset.dayNumber = row.dayNumber;
                asset.quota = row.quota;
                asset.timeLimitSeconds = row.timeLimitSeconds;
                asset.fakeRatio = row.fakeRatio;
                asset.tellCountRange = new Vector2Int(row.tellCountMin, row.tellCountMax);
                asset.tellStrengthRange = new Vector2(row.tellStrengthMin, row.tellStrengthMax);

                EditorUtility.SetDirty(asset);
                changed++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[DataSync] 에셋 갱신 {changed}개 (신규 {created}개).");

            // DB에서 지운 행은 에셋을 지우지 않는다. 실수로 아트 작업물이 날아가는 쪽이 훨씬 비싸다.
            int leftovers = tells.Count + artworks.Count + days.Count
                            - snapshot.tells.Length - snapshot.baseArtworks.Length - snapshot.days.Length;
            if (leftovers > 0)
                Debug.LogWarning($"[DataSync] DB에 없는 에셋 {leftovers}개는 그대로 뒀다. 지우려면 직접 지울 것.");
        }

        static Dictionary<string, T> Index<T>(List<T> assets) where T : UnityEngine.Object
        {
            var map = new Dictionary<string, T>();
            foreach (var asset in assets) map[asset.name] = asset;
            return map;
        }

        /// <summary>이름으로 기존 에셋을 찾고, 없으면 기본 폴더에 새로 만든다.</summary>
        static T Resolve<T>(Dictionary<string, T> existing, string assetName, string folder, ref int created)
            where T : ScriptableObject
        {
            if (string.IsNullOrEmpty(assetName))
            {
                Debug.LogWarning("[DataSync] asset_name이 빈 행을 건너뛴다.");
                return null;
            }

            if (existing.TryGetValue(assetName, out var asset)) return asset;

            ArtInspectorDataBootstrap.EnsureFolder(folder);

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, $"{folder}/{assetName}.asset");
            existing[assetName] = asset;
            created++;

            return asset;
        }

        // ---------- 에셋 참조 ----------

        /// <summary>
        /// 스프라이트를 경로가 아니라 GUID + localId로 기록한다.
        /// 아트가 파일을 옮기거나 이름을 바꿔도 연결이 안 끊긴다.
        /// </summary>
        static void CaptureReference(UnityEngine.Object target, out string guid, out long localId, out string path)
        {
            guid = "";
            localId = 0;
            path = "";

            if (target == null) return;
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out guid, out localId)) return;

            path = AssetDatabase.GetAssetPath(target);
        }

        static T ResolveReference<T>(string guid, long localId) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(guid)) return null;

            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return null;

            // 스프라이트는 텍스처의 서브 에셋일 수 있어서 localId까지 맞춰야 정확히 집힌다.
            foreach (var candidate in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(candidate is T typed)) continue;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out _, out long candidateId)) continue;
                if (candidateId == localId) return typed;
            }

            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        // ---------- 변환기 실행 ----------

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string SnapshotPath => Path.Combine(ProjectRoot, DatabaseFolder, SnapshotFileName);
        static string DatabasePath => Path.Combine(ProjectRoot, DatabaseFolder, DatabaseFileName);

        static bool RunConverter(string command, string input, string output)
        {
            string projectPath = FindConverterProject();
            if (projectPath == null)
            {
                Debug.LogWarning(
                    "[DataSync] Tools/DataSync 를 찾지 못했다. JSON까지는 만들어졌으니 리포에서 아래를 실행할 것:\n" +
                    $"  dotnet run --project Tools/DataSync -- {command} \"{input}\" \"{output}\"");
                return false;
            }

            string dotnet = FindDotnet();
            if (dotnet == null)
            {
                Debug.LogWarning(
                    "[DataSync] dotnet 실행 파일을 찾지 못했다. .NET SDK를 설치했다면 터미널에서 아래를 실행할 것:\n" +
                    $"  dotnet run --project \"{projectPath}\" -- {command} \"{input}\" \"{output}\"");
                return false;
            }

            try
            {
                EditorUtility.DisplayProgressBar("DataSync", "DB 변환 중… (첫 실행은 빌드 때문에 조금 걸린다)", 0.5f);
                return Execute(dotnet, projectPath, command, input, output);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static bool Execute(string dotnet, string projectPath, string command, string input, string output)
        {
            var startInfo = new ProcessStartInfo(dotnet)
            {
                Arguments = $"run --project \"{projectPath}\" -- {command} \"{input}\" \"{output}\"",
                WorkingDirectory = ProjectRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            var stdout = new System.Text.StringBuilder();
            var stderr = new System.Text.StringBuilder();

            try
            {
                using (var process = new Process { StartInfo = startInfo })
                {
                    // 두 스트림을 순서대로 ReadToEnd 하면 한쪽 버퍼가 차는 순간 서로 막힌다.
                    // 빌드 에러가 길게 쏟아질 때 실제로 걸리는 함정이라 이벤트로 받는다.
                    process.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
                    process.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    if (!process.WaitForExit(180_000))
                    {
                        process.Kill();
                        Debug.LogError("[DataSync] 변환기가 3분 안에 끝나지 않아 중단했다.");
                        return false;
                    }

                    if (stdout.Length > 0) Debug.Log($"[DataSync] {stdout.ToString().Trim()}");

                    if (process.ExitCode != 0)
                    {
                        Debug.LogError($"[DataSync] 변환 실패 (코드 {process.ExitCode})\n{stderr.ToString().Trim()}");
                        return false;
                    }

                    if (stderr.Length > 0) Debug.LogWarning($"[DataSync] {stderr.ToString().Trim()}");
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[DataSync] 변환기를 실행하지 못했다: {e.Message}\n" +
                    $"터미널에서 직접 실행할 것:\n" +
                    $"  dotnet run --project \"{projectPath}\" -- {command} \"{input}\" \"{output}\"");
                return false;
            }
        }

        /// <summary>
        /// Unity 프로젝트가 리포 안에 있을 수도, 리포 옆에 따로 있을 수도 있다.
        /// 프로젝트 폴더에서 위로 올라가며 찾고, 못 찾으면 사용자가 한 번 지정한 경로를 쓴다.
        /// </summary>
        static string FindConverterProject()
        {
            string remembered = EditorPrefs.GetString(ProjectPathPrefKey, "");
            if (!string.IsNullOrEmpty(remembered) && File.Exists(remembered)) return remembered;

            var directory = new DirectoryInfo(ProjectRoot);
            for (int depth = 0; depth < 4 && directory != null; depth++, directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName, "Tools", "DataSync", "DataSync.csproj");
                if (!File.Exists(candidate)) continue;

                EditorPrefs.SetString(ProjectPathPrefKey, candidate);
                return candidate;
            }

            return null;
        }

        /// <summary>
        /// Finder/탐색기에서 띄운 Unity는 셸 PATH를 물려받지 못하는 경우가 있다.
        /// PATH를 훑어보고, 없으면 표준 설치 경로까지 확인한다.
        /// </summary>
        static string FindDotnet()
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var directory in path.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(directory)) continue;

                foreach (var fileName in new[] { "dotnet", "dotnet.exe" })
                {
                    string candidate = Path.Combine(directory.Trim(), fileName);
                    if (File.Exists(candidate)) return candidate;
                }
            }

            string[] wellKnown =
            {
                "/usr/local/share/dotnet/dotnet",
                "/usr/share/dotnet/dotnet",
                "/usr/lib/dotnet/dotnet",
                "/opt/homebrew/bin/dotnet",
                @"C:\Program Files\dotnet\dotnet.exe",
            };

            foreach (var candidate in wellKnown)
                if (File.Exists(candidate)) return candidate;

            return null;
        }
    }
}
