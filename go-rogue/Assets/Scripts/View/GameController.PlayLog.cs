using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GoRogue.Game
{
    /// <summary>
    /// プレイ記録（β版）を送る（試作 ui.js の logConsent・sendLog・chooseConsent・savePendingRun・flushPendingRun）。
    /// 記録の中身はロジック側（Logic/Run/PlayLog.cs）で作る。ここは同意・保存・送信だけ。
    ///
    /// 送り先の URL と合言葉は、Git に入れない設定ファイル Assets/Resources/log_endpoint.json に置く（2026-12-16 作者の判断）。
    ///   { "url": "…", "token": "…" }
    /// ファイルがなければ送らない。開発中はテスト用の受け口を書き、公開用のビルドを作るときだけ本物に書き換える。
    /// 安全装置：Unity エディタで動かしているときに、合言葉が本物（ハッシュで比べる）なら送らない。
    /// </summary>
    public sealed partial class GameController
    {
        // 本物の受け口の合言葉の SHA-256（go-rogue-tests の receiver.spec.ts と同じ値）。
        // 合言葉は秘密の値ではなく（ゲームのページから見える）、本物に送らないための目印として比べているだけ。
        // 1つ目は今の本物（2026-12-20 から。Unity 版が送る先）、2つ目は前の本物（ブラウザ試作が送る先）。
        // 前の値を戻してしまっても本物に送らないように、前の合言葉も残しておく（2026-12-20 作者の判断）。
        // 本物の受け口の合言葉を変えたら、ここに足す（消さない）
        private static readonly string[] ProductionTokenSha256 =
        {
            "933faf4be75fea131ee08d7ccfe46173f78d9f6a8dbf29b46a3f5f064e766951",
            "652934b5f841c56a8a06eeaf860100703a29303e6328ff5ee70780cbfd33773d",
        };

        private const string KeyConsent = "gr_consent";
        private const string KeyPid = "gr_pid";
        private const string KeyPending = "gr_pending_run";

        [Serializable]
        private sealed class LogEndpoint
        {
            public string url;
            public string token;
        }

        private LogEndpoint _endpoint;
        private bool _endpointLoaded;
        private DateTime _battleStartUtc;

        /// <summary>"send" / "nosend" / null（まだ選んでいない）</summary>
        private static string LogConsent()
        {
            string v = PlayerPrefs.GetString(KeyConsent, "");
            return v == "" ? null : v;
        }

        private static string PlayerId()
        {
            string id = PlayerPrefs.GetString(KeyPid, "");
            if (id == "")
            {
                const string chars = "abcdefghijklmnopqrstuvwxyz0123456789";
                var sb = new StringBuilder("p");
                var r = new System.Random();
                for (int i = 0; i < 7; i++)
                {
                    sb.Append(chars[r.Next(chars.Length)]);
                }

                id = sb.ToString();
                PlayerPrefs.SetString(KeyPid, id);
                PlayerPrefs.Save();
            }

            return id;
        }

        private static string DeviceKind()
        {
            return Application.isMobilePlatform ? "mobile" : "pc";
        }

        /// <summary>送り元（試作の location.origin）。エディタは "editor"</summary>
        private static string LogFrom()
        {
            if (Application.isEditor)
            {
                return "editor";
            }

            try
            {
                var u = new Uri(Application.absoluteURL);
                return u.GetLeftPart(UriPartial.Authority);
            }
            catch (Exception)
            {
                return Application.platform.ToString();
            }
        }

        private LogEndpoint Endpoint()
        {
            if (!_endpointLoaded)
            {
                _endpointLoaded = true;
                var asset = Resources.Load<TextAsset>("log_endpoint");
                if (asset != null)
                {
                    try
                    {
                        _endpoint = JsonUtility.FromJson<LogEndpoint>(asset.text);
                    }
                    catch (Exception)
                    {
                        _endpoint = null;
                    }
                }

                if (_endpoint == null || string.IsNullOrEmpty(_endpoint.url) || string.IsNullOrEmpty(_endpoint.token))
                {
                    _endpoint = null;
                    Debug.Log("プレイ記録：送り先の設定（Resources/log_endpoint.json）がないので送らない");
                }
                else if (Application.isEditor && System.Array.IndexOf(ProductionTokenSha256, Sha256(_endpoint.token)) >= 0)
                {
                    // 安全装置：エディタから本物の受け口へは送らない
                    _endpoint = null;
                    Debug.LogWarning("プレイ記録：エディタでは本物の受け口へ送らない（log_endpoint.json の合言葉が本物）。テスト用の受け口に書き換える");
                }
            }

            return _endpoint;
        }

        private static string Sha256(string s)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder();
                foreach (byte b in hash)
                {
                    sb.Append(b.ToString("x2"));
                }

                return sb.ToString();
            }
        }

        /// <summary>記録を送る。force でなければ、送るを選んだ人だけ</summary>
        private void SendLog(string kind, List<KeyValuePair<string, object>> fields, bool force = false)
        {
            SendLogJson(kind, PlayLog.Json(fields), force);
        }

        /// <summary>記録を送る（項目は JSON の組の文字）</summary>
        private void SendLogJson(string kind, string fieldsJson, bool force = false)
        {
            if (!force && LogConsent() != "send")
            {
                return;
            }

            var ep = Endpoint();
            if (ep == null)
            {
                return;
            }

            string body = PlayLog.Body(ep.token, kind, LogFrom(), PlayerId(), DeviceKind(), DateTime.UtcNow, fieldsJson);
            StartCoroutine(PostLog(ep.url, kind, body));
        }

        private static IEnumerator PostLog(string url, string kind, string body)
        {
            // 試作と同じく text/plain で送る（ブラウザの事前の問い合わせ（CORS のプリフライト）を起こさないため）
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "text/plain;charset=utf-8");
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"プレイ記録 {kind}：{req.downloadHandler.text}");
                }
                else
                {
                    Debug.LogWarning($"プレイ記録 {kind}：送れなかった（{req.error}）");
                }
            }
        }

        /// <summary>送るかどうかを選ぶ窓（when：first / settings）</summary>
        private void ChooseConsent(string when, Action after)
        {
            float y = BeginOverlay("プレイ記録の送信", 560f, false);
            y = OverlayText(y, "ゲームの調整のため、対局と挑戦の結果（キャラクター、相手、勝敗、使った石など）を匿名で送ります。名前や個人を特定できる情報は送りません。", 26f, 100f);
            y = OverlayText(y, "「送らない」を選んだ場合も、送らないを選んだことだけは記録します。あとからタイトル画面で変えられます。", 22f, 70f);
            y -= 20f;
            OverlayButton(-220f, y, 400f, 96f, "送らない", () => SetConsent("nosend", when, after));
            OverlayButton(220f, y, 400f, 96f, "送る", () => SetConsent("send", when, after), true);
            FitOverlay(y - 96f);
        }

        private void SetConsent(string choice, string when, Action after)
        {
            PlayerPrefs.SetString(KeyConsent, choice);
            PlayerPrefs.Save();
            SendLog("consent", PlayLog.Consent(choice, when), true);
            after?.Invoke();
        }

        /// <summary>タイトルに出す、今の設定の文字</summary>
        private static string ConsentLabel()
        {
            string c = LogConsent();
            return c == "send" ? "送る" : c == "nosend" ? "送らない" : "未設定";
        }

        // ---------------------------------------------------------------- 挑戦の記録

        /// <summary>挑戦を始めたとき：前に途中で閉じた挑戦の記録を送り、新しい挑戦の記録を始める</summary>
        private void BeginRunLog()
        {
            FlushPendingRun();
            _run.Log = RunLog.Begin(PlayerId(), DateTime.UtcNow);
        }

        /// <summary>途中でやめた挑戦に備えて、挑戦の記録を保存しておく（次に挑戦を始めたときに送る）</summary>
        private void SavePendingRun()
        {
            if (_run?.Log == null)
            {
                return;
            }

            PlayerPrefs.SetString(KeyPending, PlayLog.Json(PlayLog.RunRecord(_run, "abandoned", DateTime.UtcNow)));
            PlayerPrefs.Save();
        }

        private void FlushPendingRun()
        {
            string s = PlayerPrefs.GetString(KeyPending, "");
            if (s == "")
            {
                return;
            }

            PlayerPrefs.DeleteKey(KeyPending);
            PlayerPrefs.Save();
            SendLogJson("run", s); // 保存しておいた記録をそのまま送る
        }

        /// <summary>挑戦が終わった（clear / gameover / abandoned）。保存しておいた記録は消す</summary>
        private void EndRunLog(string result)
        {
            if (_run?.Log == null)
            {
                return;
            }

            PlayerPrefs.DeleteKey(KeyPending);
            PlayerPrefs.Save();
            SendLog("run", PlayLog.RunRecord(_run, result, DateTime.UtcNow));
            _run.Log = null;
        }

        /// <summary>1局が終わった（ApplyResult のあと）</summary>
        private void LogBattle(BattleSummary sum)
        {
            if (_run?.Log == null)
            {
                return;
            }

            SendLog("battle", PlayLog.Battle(_run, sum, (DateTime.UtcNow - _battleStartUtc).TotalSeconds));
            SavePendingRun();
        }

        private void LogReward(IList<string> offer, string pick)
        {
            if (_run?.Log == null)
            {
                return;
            }

            _run.Log.AddReward(_run.RewardType, offer, pick);
            SavePendingRun();
        }
    }
}
