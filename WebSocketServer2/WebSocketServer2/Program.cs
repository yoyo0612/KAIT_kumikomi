using System;
using System.Collections.Concurrent;
using System.Threading;

using System.Xml.Serialization;
using System.Net;
using System.IO.Ports;
using System.ComponentModel;
using System.Text;
using System.Text.Json;

using WebSocketSharp;
using WebSocketSharp.Server;

namespace WebSocketServer2
{
    // WebSocketサービスroboCmdの定義
    public class roboCmd : WebSocketBehavior
    {
        // WebSocketで受信した時の処理
        protected override void OnMessage(MessageEventArgs e)
        {
            if (e.IsBinary)
            {
                // 受信データがバイナリの場合
                // イベント引数(e)の持つRawDataからデータを取り出す
                byte[] data = e.RawData;

                // 受信したデータを表示
                Console.WriteLine("binary: " + data[0].ToString());

                // シリアルポート（Programクラスが持っているserialPortオブジェクト）が開いていた場合
                if (Program.serialPort.IsOpen)
                {
                    // シリアルポートからメセージを送信
                    // 配列dataの0番目から1バイト送信
                    Program.serialPort.Write(data, 0, 1);
                }
            }
            else
            {
                // 受信データがテキストの場合
                // イベント引数(e)の持つDataメンバを文字列にmsgに代入
                String msg = e.Data;
                // 受信した文字列を表示
                Console.WriteLine("test: " + msg);
            }
        }

        // WebSocketが閉じられた時の処理
        protected override void OnClose(CloseEventArgs e)
        {
            // mbed に64 を送信 
            byte[] data = new byte[1];
            data[0] = 64;
            if (Program.serialPort.IsOpen)
            {
                //  シリアルポートからメセージを送信 
                //  配列data の0 番目から1 バイト送信 
                Program.serialPort.Write(data, 0, 1);
            }
            Console.WriteLine("回線を閉じました");
        }
        // WebSocket に接続した時の時の処理 
        protected override void OnOpen()
        {
            byte[] data = new byte[1];
            data[0] = 32;
            if (Program.serialPort.IsOpen)
            {
                //  シリアルポートからメセージを送信 
                //  配列data の0 番目から1 バイト送信 
                Program.serialPort.Write(data, 0, 1);
            }
            Console.WriteLine("接続しました");

        }
    }

    public class HanahudaCardInfo
    {
        public int Id { get; set; }
        public int Month { get; set; }
        public string MonthName { get; set; }
        public string Kind { get; set; }
        public string Title { get; set; }
        public int Points { get; set; }
    }

    public static class HanahudaCatalog
    {
        public static readonly HanahudaCardInfo[] Cards = BuildCards();

        private static HanahudaCardInfo[] BuildCards()
        {
            string[] kinds = { "光", "動物", "短冊", "カス" };
            int[] points = { 20, 10, 5, 1 };
            string[] monthNames = { "松", "梅", "桜", "藤", "菖蒲", "牡丹", "萩", "芒", "菊", "紅葉", "柳", "桐" };

            var cards = new List<HanahudaCardInfo>();
            int id = 0;

            for (int month = 1; month <= 12; month++)
            {
                for (int kindIndex = 0; kindIndex < 4; kindIndex++)
                {
                    cards.Add(new HanahudaCardInfo
                    {
                        Id = id,
                        Month = month,
                        MonthName = monthNames[month - 1],
                        Kind = kinds[kindIndex],
                        Title = month.ToString() + "月 " + kinds[kindIndex],
                        Points = points[kindIndex]
                    });
                    id++;
                }
            }

            return cards.ToArray();
        }

        public static HanahudaCardInfo GetCard(int cardId)
        {
            return Cards[cardId];
        }
    }

    public class HanahudaMatchState
    {
        public string[] SessionIds { get; private set; } = new string[2];
        public string[] PlayerNames { get; private set; } = new[] { "Player 1", "Player 2" };
        public bool[] Connected { get; private set; } = new bool[2];
        public List<int>[] Hands { get; private set; } = new[] { new List<int>(), new List<int>() };
        public List<int>[] Captured { get; private set; } = new[] { new List<int>(), new List<int>() };
        public List<int> Field { get; private set; } = new List<int>();
        public List<int> Deck { get; private set; } = new List<int>();
        public int CurrentTurn { get; private set; }
        public bool Started { get; private set; }
        public bool Finished { get; private set; }
        public string StatusMessage { get; private set; } = "接続待ちです";
        public string WinnerText { get; private set; } = "";
        public string LastAction { get; private set; } = "";

        public bool AssignPlayer(string sessionId, string playerName, out int playerIndex, out string message)
        {
            playerIndex = -1;
            message = "";

            for (int index = 0; index < 2; index++)
            {
                if (SessionIds[index] == sessionId)
                {
                    playerIndex = index;
                    if (!string.IsNullOrWhiteSpace(playerName))
                    {
                        PlayerNames[index] = playerName.Trim();
                    }
                    Connected[index] = true;
                    message = PlayerNames[index] + " として再接続しました";
                    return true;
                }
            }

            for (int index = 0; index < 2; index++)
            {
                if (string.IsNullOrEmpty(SessionIds[index]))
                {
                    SessionIds[index] = sessionId;
                    playerIndex = index;
                    Connected[index] = true;
                    if (!string.IsNullOrWhiteSpace(playerName))
                    {
                        PlayerNames[index] = playerName.Trim();
                    }
                    message = PlayerNames[index] + " が参加しました";
                    TryStartGame();
                    return true;
                }
            }

            message = "観戦モードです。対戦枠はすでに埋まっています";
            return false;
        }

        public void Disconnect(string sessionId)
        {
            for (int index = 0; index < 2; index++)
            {
                if (SessionIds[index] == sessionId)
                {
                    SessionIds[index] = null;
                    Connected[index] = false;
                    StatusMessage = PlayerNames[index] + " が切断しました";
                    LastAction = StatusMessage;
                    break;
                }
            }
        }

        public void Restart()
        {
            Deck = Enumerable.Range(0, 48).OrderBy(_ => Random.Shared.Next()).ToList();
            Field = new List<int>();
            Hands = new[] { new List<int>(), new List<int>() };
            Captured = new[] { new List<int>(), new List<int>() };
            CurrentTurn = 0;
            Started = true;
            Finished = false;
            WinnerText = "";
            LastAction = "新しい対局を開始しました";

            for (int i = 0; i < 8; i++)
            {
                Hands[0].Add(DrawCard());
                Hands[1].Add(DrawCard());
            }

            for (int i = 0; i < 8; i++)
            {
                Field.Add(DrawCard());
            }

            StatusMessage = PlayerNames[CurrentTurn] + " の番です";
        }

        public bool TryPlayCard(int playerIndex, int handCardId, int? fieldCardId, out string message)
        {
            message = "";

            if (!Started || Finished)
            {
                message = "対局が開始されていません";
                return false;
            }

            if (playerIndex != CurrentTurn)
            {
                message = "あなたの番ではありません";
                return false;
            }

            if (!Hands[playerIndex].Contains(handCardId))
            {
                message = "選択した手札が見つかりません";
                return false;
            }

            var playedCard = HanahudaCatalog.GetCard(handCardId);
            Hands[playerIndex].Remove(handCardId);

            List<int> matchingFieldCards = Field.Where(cardId => HanahudaCatalog.GetCard(cardId).Month == playedCard.Month).ToList();

            if (matchingFieldCards.Count > 0)
            {
                int captureFieldId = matchingFieldCards[0];
                if (fieldCardId.HasValue && matchingFieldCards.Contains(fieldCardId.Value))
                {
                    captureFieldId = fieldCardId.Value;
                }

                Field.Remove(captureFieldId);
                CaptureCards(playerIndex, handCardId, captureFieldId);
                message = PlayerNames[playerIndex] + " が " + playedCard.Title + " を " + HanahudaCatalog.GetCard(captureFieldId).Title + " と一緒に取りました";
            }
            else
            {
                Field.Add(handCardId);
                message = PlayerNames[playerIndex] + " が " + playedCard.Title + " を場に出しました";
            }

            if (Deck.Count > 0)
            {
                int drawnCardId = DrawCard();
                var drawnCard = HanahudaCatalog.GetCard(drawnCardId);
                List<int> drawMatches = Field.Where(cardId => HanahudaCatalog.GetCard(cardId).Month == drawnCard.Month).ToList();

                if (drawMatches.Count > 0)
                {
                    int captureFieldId = drawMatches[0];
                    Field.Remove(captureFieldId);
                    CaptureCards(playerIndex, drawnCardId, captureFieldId);
                    message += " / 引いた " + drawnCard.Title + " で " + HanahudaCatalog.GetCard(captureFieldId).Title + " を取りました";
                }
                else
                {
                    Field.Add(drawnCardId);
                    message += " / 引いた " + drawnCard.Title + " は場へ";
                }
            }

            LastAction = message;

            if (Hands[0].Count == 0 && Hands[1].Count == 0 && Deck.Count == 0)
            {
                FinishGame();
            }
            else
            {
                CurrentTurn = 1 - CurrentTurn;
                StatusMessage = PlayerNames[CurrentTurn] + " の番です";
            }

            return true;
        }

        public bool TryGetPlayerIndex(string sessionId, out int playerIndex)
        {
            for (int index = 0; index < 2; index++)
            {
                if (SessionIds[index] == sessionId)
                {
                    playerIndex = index;
                    return true;
                }
            }

            playerIndex = -1;
            return false;
        }

        public bool TryStartGame()
        {
            if (Started || Finished)
            {
                return false;
            }

            if (Connected[0] && Connected[1])
            {
                Restart();
                return true;
            }

            StatusMessage = "相手の接続待ちです";
            return false;
        }

        private void CaptureCards(int playerIndex, int playedCardId, int fieldCardId)
        {
            Captured[playerIndex].Add(playedCardId);
            Captured[playerIndex].Add(fieldCardId);
        }

        private int DrawCard()
        {
            int lastIndex = Deck.Count - 1;
            int cardId = Deck[lastIndex];
            Deck.RemoveAt(lastIndex);
            return cardId;
        }

        private void FinishGame()
        {
            Started = false;
            Finished = true;

            int score0 = GetScore(0);
            int score1 = GetScore(1);

            if (score0 > score1)
            {
                WinnerText = PlayerNames[0] + " の勝ちです";
            }
            else if (score1 > score0)
            {
                WinnerText = PlayerNames[1] + " の勝ちです";
            }
            else
            {
                WinnerText = "引き分けです";
            }

            StatusMessage = WinnerText;
            LastAction = "対局終了";
        }

        public int GetScore(int playerIndex)
        {
            int yakuPoints = GetYakuPoints(playerIndex);
            return yakuPoints;
        }

        private int GetYakuPoints(int playerIndex)
        {
            List<int> capturedCards = Captured[playerIndex];

            int light = 0;
            int tane = 0;
            int tan = 0;
            int kasu = 0;
            int redTan = 0;
            int blueTan = 0;
            int animals = 0;
            bool hasRain = false;

            foreach (int cardId in capturedCards)
            {
                HanahudaCardInfo card = HanahudaCatalog.GetCard(cardId);
                int month = card.Month;
                int number = (card.Id % 4) + 1;

                if ((month == 1 && number == 2) || (month == 3 && number == 1) || (month == 8 && number == 1) || (month == 11 && number == 1) || (month == 12 && number == 1))
                {
                    light++;
                }
                else if ((month == 2 && number == 1) || (month == 4 && number == 1) || (month == 5 && number == 1) || (month == 6 && number == 1) || (month == 7 && number == 1) || (month == 8 && number == 2) || (month == 9 && number == 1) || (month == 10 && number == 1) || (month == 11 && number == 3))
                {
                    tane++;
                    if ((month == 6 && number == 1) || (month == 7 && number == 1) || (month == 10 && number == 1))
                    {
                        animals++;
                    }
                }
                else if ((month == 1 && number == 1) || (month == 2 && number == 2) || (month == 3 && number == 2) || (month == 4 && number == 2) || (month == 5 && number == 2) || (month == 6 && number == 2) || (month == 7 && number == 2) || (month == 9 && number == 2) || (month == 10 && number == 2) || (month == 11 && number == 2))
                {
                    tan++;
                }
                else
                {
                    kasu++;
                }

                if ((month == 1 && number == 1) || (month == 2 && number == 2) || (month == 3 && number == 2))
                {
                    redTan++;
                }
                if ((month == 6 && number == 2) || (month == 9 && number == 2) || (month == 10 && number == 2))
                {
                    blueTan++;
                }
                if (month == 11 && number == 1)
                {
                    hasRain = true;
                }
            }

            int score = 0;

            if (light == 5)
            {
                score += 10;
            }
            else if (light == 4 && !hasRain)
            {
                score += 8;
            }
            else if (light == 4 && hasRain)
            {
                score += 7;
            }
            else if (light == 3 && !hasRain)
            {
                score += 5;
            }

            if (animals == 3)
            {
                score += 5;
            }

            if (redTan == 3)
            {
                score += 5;
            }

            if (blueTan == 3)
            {
                score += 5;
            }

            if (tane >= 10)
            {
                score += (tane - 9);
            }

            if (tan >= 10)
            {
                score += (tan - 9);
            }

            if (kasu >= 10)
            {
                score += (kasu - 9);
            }

            return score;
        }

        public int GetCapturedCount(int playerIndex)
        {
            return Captured[playerIndex].Count;
        }

        public int GetHandCount(int playerIndex)
        {
            return Hands[playerIndex].Count;
        }

        public int GetFieldCount()
        {
            return Field.Count;
        }
    }

    public class hanahudaCmd : WebSocketBehavior
    {
        private static readonly object GameLock = new object();
        private static readonly HanahudaMatchState Game = new HanahudaMatchState();
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        protected override void OnOpen()
        {
            Program.Log("[hanahuda] OnOpen session=" + ID);
            lock (GameLock)
            {
                if (Game.TryStartGame())
                {
                    Program.Log("[hanahuda] game started by open session=" + ID);
                    BroadcastState();
                }
                else
                {
                    Program.Log("[hanahuda] send state to session=" + ID);
                    SendStateTo(ID);
                }
            }
        }

        protected override void OnMessage(MessageEventArgs e)
        {
            Program.Log("[hanahuda] OnMessage session=" + ID + " isText=" + e.IsText + " size=" + (e.Data == null ? 0 : e.Data.Length));
            if (e.IsText == false)
            {
                Program.Log("[hanahuda] ignore non-text message session=" + ID);
                return;
            }

            JsonDocument doc;
            try
            {
                Program.Log("[hanahuda] raw=" + e.Data);
                doc = JsonDocument.Parse(e.Data);
            }
            catch
            {
                Program.Log("[hanahuda] JSON parse error session=" + ID);
                SendJson(new { type = "error", message = "メッセージ形式が不正です" });
                return;
            }

            using (doc)
            {
                JsonElement root = doc.RootElement;
                string type = root.TryGetProperty("type", out JsonElement typeElement) ? typeElement.GetString() : "";
                Program.Log("[hanahuda] type=" + type + " session=" + ID);

                lock (GameLock)
                {
                    if (type == "join")
                    {
                        string name = root.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : "";
                        Program.Log("[hanahuda] join name=" + name + " session=" + ID);
                        bool joined = Game.AssignPlayer(ID, name, out int playerIndex, out string message);
                        Program.Log("[hanahuda] join result joined=" + joined + " playerIndex=" + playerIndex + " message=" + message);
                        SendJson(new
                        {
                            type = "joinResult",
                            joined = joined,
                            playerIndex = playerIndex,
                            message = message
                        });
                        BroadcastState();
                        return;
                    }

                    if (type == "play")
                    {
                        if (!Game.TryGetPlayerIndex(ID, out int playerIndex))
                        {
                            Program.Log("[hanahuda] play rejected: not joined session=" + ID);
                            SendJson(new { type = "error", message = "参加が必要です" });
                            return;
                        }

                        int handCardId = ParseCardId(root.GetProperty("handCardId"));
                        int? fieldCardId = null;
                        if (root.TryGetProperty("fieldCardId", out JsonElement fieldCardElement) && fieldCardElement.ValueKind != JsonValueKind.Null)
                        {
                            fieldCardId = ParseCardId(fieldCardElement);
                        }

                        Program.Log("[hanahuda] play request playerIndex=" + playerIndex + " handCardId=" + handCardId + " fieldCardId=" + (fieldCardId.HasValue ? fieldCardId.Value.ToString() : "null"));
                        bool ok = Game.TryPlayCard(playerIndex, handCardId, fieldCardId, out string message);
                        Program.Log("[hanahuda] play result ok=" + ok + " message=" + message);
                        SendJson(new
                        {
                            type = "actionResult",
                            ok = ok,
                            message = message
                        });
                        BroadcastState();
                        return;
                    }

                    if (type == "restart")
                    {
                        Program.Log("[hanahuda] restart requested session=" + ID);
                        Game.Restart();
                        BroadcastState();
                        return;
                    }

                    Program.Log("[hanahuda] unknown command type=" + type + " session=" + ID);
                    SendJson(new { type = "error", message = "不明なコマンドです" });
                }
            }
        }

        protected override void OnClose(CloseEventArgs e)
        {
            Program.Log("[hanahuda] OnClose session=" + ID + " code=" + e.Code + " reason=" + e.Reason);
            lock (GameLock)
            {
                Game.Disconnect(ID);
                BroadcastState();
            }
        }

        private void BroadcastState()
        {
            Program.Log("[hanahuda] BroadcastState start");
            for (int index = 0; index < 2; index++)
            {
                if (Game.SessionIds[index] != null)
                {
                    Program.Log("[hanahuda] BroadcastState -> session=" + Game.SessionIds[index]);
                    SendStateTo(Game.SessionIds[index]);
                }
            }
        }

        private void SendStateTo(string sessionId)
        {
            if (!Game.TryGetPlayerIndex(sessionId, out int playerIndex))
            {
                return;
            }

            var payload = new
            {
                type = "state",
                playerIndex = playerIndex,
                connected = Game.Connected,
                started = Game.Started,
                finished = Game.Finished,
                statusMessage = Game.StatusMessage,
                lastAction = Game.LastAction,
                currentTurn = Game.CurrentTurn,
                currentTurnName = Game.PlayerNames[Game.CurrentTurn],
                deckCount = Game.Deck.Count,
                field = Game.Field.Select(cardId => BuildCardView(cardId)).ToArray(),
                hand = Game.Hands[playerIndex].Select(cardId => BuildCardView(cardId)).ToArray(),
                taken = new[]
                {
                    Game.Captured[0].Select(cardId => BuildCardView(cardId)).ToArray(),
                    Game.Captured[1].Select(cardId => BuildCardView(cardId)).ToArray()
                },
                handCount = Game.GetHandCount(playerIndex),
                opponentHandCount = Game.GetHandCount(1 - playerIndex),
                scores = new[] { Game.GetScore(0), Game.GetScore(1) },
                capturedCounts = new[] { Game.GetCapturedCount(0), Game.GetCapturedCount(1) },
                playerNames = Game.PlayerNames,
                winnerText = Game.WinnerText
            };

            Program.Log("[hanahuda] SendStateTo session=" + sessionId + " playerIndex=" + playerIndex + " turn=" + Game.CurrentTurn + " started=" + Game.Started + " finished=" + Game.Finished + " deck=" + Game.Deck.Count + " field=" + Game.Field.Count + " hand=" + Game.Hands[playerIndex].Count);
            Sessions.SendTo(JsonSerializer.Serialize(payload, JsonOptions), sessionId);
        }

        private void SendJson(object payload)
        {
            Send(JsonSerializer.Serialize(payload, JsonOptions));
        }

        private static object BuildCardView(int cardId)
        {
            HanahudaCardInfo card = HanahudaCatalog.GetCard(cardId);
            int month = (card.Id / 4) + 1;
            int number = (card.Id % 4) + 1;
            return new
            {
                id = month.ToString() + "-" + number.ToString(),
                cardId = card.Id,
                month = card.Month,
                monthName = card.MonthName,
                kind = card.Kind,
                title = card.Title,
                points = card.Points
            };
        }

        private static int ParseCardId(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Number)
            {
                return element.GetInt32();
            }

            if (element.ValueKind == JsonValueKind.String)
            {
                return ParseCardId(element.GetString());
            }

            throw new FormatException("card id must be a number or string");
        }

        private static int ParseCardId(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new FormatException("card id is empty");
            }

            string[] parts = value.Split('-');
            if (parts.Length != 2)
            {
                return int.Parse(value);
            }

            int month = int.Parse(parts[0]);
            int number = int.Parse(parts[1]);
            return ((month - 1) * 4) + (number - 1);
        }
    }

    internal class Program
    {
        // 他のクラスでも使用するのでpublicを付けている
        public static SerialPort serialPort = new SerialPort();

        // HTTPサーバ
        static HttpServer httpServer;

        static BackgroundWorker serialReader;

        // アプリケーションの設定オブジェクト
        static private Settings settings = new Settings();
        
        
        // ブラウザとの通信を行うWebSocketサーバ
        //static WebSocketServer ws;
        //  ブラウザへ定期的に送るデータ
        //static int sendData = 0;

        public static void Log(string message)
        {
            Console.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + message);
        }

        // IPアドレスを取得するメソッド
        static string getIPAddress()
        {
            string ipaddress = "";
            // プログラムを実行しているマシンのホスト名を取得
            IPHostEntry ipentry = Dns.GetHostEntry(Dns.GetHostName());

            // IPアドレスのリストからIPv4アドレスを取り出す
            foreach (IPAddress ip in ipentry.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    ipaddress = ip.ToString();
                    //Console.WriteLine("Addr:" + ipaddress);
                    if(ipaddress!="127.0.0.1") break;
                }
            }
            // 見つかったアドレスを文字列に変換したものを戻す
            return ipaddress;
        }

        static void Main(string[] args)
        {
            string settingsPath = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "settings.xml";
            if (File.Exists(settingsPath) == false)
            {
                Console.WriteLine("settings.xmlファイル読み込みに失敗しました。ファイルが存在しません");
                return;
            }
            else if (settings.Load(settingsPath) == false)
            {
                Console.WriteLine("settings.xmlファイル読み込みに失敗しました。フォーマットあるいはデータ形式が間違っています");
                return;
            }
            // シリアルポートの準備
            if (settings.SerialPortName == "NONE")
            {
                Log("シリアルポート出力無しで動作します");
            }
            else
            {
                try
                {
                    serialPort.PortName = settings.SerialPortName;      // シリアルポート名の設定
                    serialPort.BaudRate = 115200;                       // シリアルポートの通信速度を115200[bps]にする
                    serialPort.Parity = System.IO.Ports.Parity.None;    //  パリティは使わない
                    serialPort.DataBits = 8;                            // データのサイズを8ビットにする
                    serialPort.StopBits = System.IO.Ports.StopBits.One; // ストップビットは1
                    serialPort.Open();                                  // シリアルポートを開く           
                    Log("シリアルポートを開きました: " + settings.SerialPortName);
                }
                catch (IOException)
                {
                    Log("シリアルポートのオープンに失敗しました: " + settings.SerialPortName);
                    // プログラムを終了する
                    return;
                }
            }


            string ipAddress = getIPAddress();      // IPアドレス
            Log("Addr:" + ipAddress); // IPアドレスを表示する

            httpServer = new HttpServer("http://" + ipAddress + ":3000");

            // ルートパスを登録(カレントディレクトリ内のpublic)
            httpServer.DocumentRootPath = "./public";

            // onGetハンドラーの登録
            httpServer.OnGet += HttpServer_OnGet;

            // サービスroboCmdを/roboとして登録する
            httpServer.AddWebSocketService<roboCmd>("/robo");

            // 花札対戦用サービスを/hanahudaとして登録する
            httpServer.AddWebSocketService<hanahudaCmd>("/hanahuda");

            // Webサーバを起動
            httpServer.Start();
            Log("WebSocketサーバを起動しました /hanahuda, /robo");

            if(serialPort.IsOpen)
            {
                // シリアルポートからの受信用バックグラウンドワーカを生成
                serialReader = new BackgroundWorker();
                // バックグラウンドワーカの処理を途中で止めることができるようにする
                serialReader.WorkerSupportsCancellation = true;
                // バックグラウンド処理を登録
                serialReader.DoWork += SerialReader_DoWork;
                // バックグラウンドワーカが終了した時の処理を登録
                serialReader.RunWorkerCompleted += SerialReader_RunWorkerCompleted;
                // バックグラウンドワーカの開始
                serialReader.RunWorkerAsync();
                Log("serialReaderを開始しました");
            }

            Console.ReadKey(true);  // 何かキー入力があるまで待つ

            // バックグラウンドワーカを途中で止める
            serialReader.CancelAsync();
            // WebServerを終了する
            httpServer.Stop();

            // シリアルポートが開いていた場合
            if (serialPort.IsOpen)
            {
                serialPort.Close();     // シリアルポートを閉じる
            }
        }

        private static void SerialReader_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            Log("serialReaderが終了しました");
        }

        private static void SerialReader_DoWork(object sender, DoWorkEventArgs e)
        {
            // 呼び出したバックグラウンドワーカを取得
            BackgroundWorker worker = (BackgroundWorker)sender;

            byte[] recData = new byte[3];
            // 受信バッファをクリアする
            serialPort.DiscardInBuffer();
            Log("serialReaderループ開始");

            while (true)
            {
                // 受信したバイト数を確認する
                int recBytes = serialPort.BytesToRead;

                // 3バイト以上受信していた場合は
                if (recBytes >= 3)
                {
                    // 3バイト取り出す
                    serialPort.Read(recData, 0, 3);
                    Log("serial受信 cmd=" + recData[0] + " dataLow=" + recData[1] + " dataHigh=" + recData[2]);

                    // 登録名が/roboであるWebSocketサービスに接続しているブラウザ数が0でなければ
                    if (httpServer.WebSocketServices["/robo"].Sessions.Count != 0)
                    {
                        // 登録名が/roboであるWebSocketサービスに接続しているブラウザにデータを送信する
                        httpServer.WebSocketServices["/robo"].Sessions.Broadcast(recData);
                        Log("/roboへ broadcast しました size=3");
                    }

                    // コマンド部を取り出す
                    byte cmd = recData[0];
                    // recData[1],rec[2]を使って符号なし16ビット変数を復元(以下の2行は同じ意味)
                    //UInt16 data = (UInt16)((UInt16)(recData[2] << 8) | (UInt16)(recData[1]));
                    UInt16 data = BitConverter.ToUInt16(recData, 1);
                    // コマンド部とデータ部を表示
                    Console.WriteLine("cmd:" + cmd.ToString() + " data:" + data.ToString());
                }

                // キャンセルされてないか定期的にチェック
                if (worker.CancellationPending)
                {
                    // キャンセルされた場合はwhileループを抜ける
                    e.Cancel = true;
                    Log("serialReaderキャンセル検出");
                    break;
                }
            }
            Log("serialReaderが終了します");
        }

        private static void HttpServer_OnGet(object sender, HttpRequestEventArgs e)
        {
            // httpの要求情報を取り出す
            WebSocketSharp.Net.HttpListenerRequest req = e.Request;
            // httpの応答用のオブジェクトを取り出す
            WebSocketSharp.Net.HttpListenerResponse res = e.Response;

            string path = req.RawUrl;
            // 要求されたパスが/の場合はindex.htmlを要求されたものとする
            if (path == "/") path += "index.html";
            else if (!Path.HasExtension(path) && !path.EndsWith("/")) path += "/index.html";

            byte[] contents;

            if (!e.TryReadFile(path, out contents)) // ファイルが存在しない場合は
            {
                // ファイルが無かったことをブラウザへ伝える
                res.StatusCode = (int)WebSocketSharp.Net.HttpStatusCode.NotFound;
                return;
            }

            if (path.EndsWith(".html"))                 // 拡張子がhtmlの場合
            {
                res.ContentType = "text/html";          // 応答の中身はhtmlテキストである
                res.ContentEncoding = Encoding.UTF8;    // 文字コードはUTF8を使用している
            }
            else if (path.EndsWith(".js"))                  // 拡張子がjsの場合
            {
                res.ContentType = "application/javascript"; // 応答の中身はjavascriptプログラムである
                res.ContentEncoding = Encoding.UTF8;        // 文字コードはUTF8を使用している
            }
            else if (path.EndsWith(".css"))                // 拡張子がcssの場合
            {
                res.ContentType = "text/css";
                res.ContentEncoding = Encoding.UTF8;
            }


            // ブラウザへ応答を送信する
            res.ContentLength64 = contents.LongLength; 
            res.Close(contents, true);
        }

    }


    /// <summary>
    /// アプリケーションの設定
    /// </summary>
    public class Settings
    {
        /// <summary>
        /// mbedとの通信に使用するシリアルポート名
        /// </summary>
        public string SerialPortName { set; get; }


        /// <summary>
        /// settings.xmlの読み出し
        /// </summary>
        /// <param name="filename"></param>
        /// <returns>読み込みに成功した場合はtrue</returns>
        public bool Load(string filename)
        {
            // XMLシリアライザを生成
            XmlSerializer serializer = new XmlSerializer(typeof(Settings)); // XMLシリアライザ
                                                                            // 一時保存用
            Settings settings = new Settings();
            // 設定値の読み込み
            try
            {
                using (var streamReader = new FileStream(filename, FileMode.Open))
                {
                    settings = (Settings)serializer.Deserialize(streamReader);
                }
            }
            catch
            {
                return false;
            }

            // データのコピー
            this.SerialPortName = settings.SerialPortName;

            return true;
        }

        /// <summary>
        /// settings.xmlの書き込み
        /// </summary>
        /// <param name="filename"></param>
        /// <returns>読み込みに成功した場合はtrue</returns>
        public bool Save(string filename)
        {
            XmlSerializer xmlSerializer = new XmlSerializer(typeof(Settings));
            // 一時保存用
            Settings settings = new Settings();

            settings.SerialPortName = SerialPortName;

            try
            {
                using (var streamWriter = new FileStream(filename, FileMode.Create))
                {
                    xmlSerializer.Serialize(streamWriter, settings);
                    streamWriter.Flush();
                }
            }
            catch
            {
                return false;
            }

            return true;
        }

    }

}
