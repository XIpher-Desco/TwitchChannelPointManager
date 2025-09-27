using System;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using TwitchLib.Api;
using TwitchLib.Api.Auth;
using Microsoft.Extensions.Configuration; // ← 追加

namespace TwitchChannelPointManager
{
    public partial class MainWindow : Window
    {
        private TwitchAPI api;
        private string redirectUrl = "http://localhost:3000";
        private readonly IConfiguration _configuration;


        public MainWindow() // ← コンストラクタをシンプルなものに戻す
        {
            InitializeComponent();

            _configuration = new ConfigurationBuilder()
                .AddUserSecrets<MainWindow>() // このプロジェクトのユーザーシークレットを読み込む設定
                .Build();

            api = new TwitchAPI();
            // 設定オブジェクトからClientIdを取得してセット
            api.Settings.ClientId = _configuration["TwitchApi:ClientId"];
        }

        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 認証URLを生成し、ブラウザで開く
                var authUrl = api.Auth.GetAuthorizationCodeUrl(
                    redirectUrl,
                    new[] { TwitchLib.Api.Core.Enums.AuthScopes.Helix_Channel_Manage_Redemptions }
                );
                Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });

                // 認証後のリダイレクトを受け取る
                var authCode = await ListenForAuthCode();


                var clientSecret = _configuration["TwitchApi:ClientSecret"]; 
                // 認証コードを使ってアクセストークンを取得
                var response = await api.Auth.GetAccessTokenFromCodeAsync(authCode, clientSecret, redirectUrl);
                api.Settings.AccessToken = response.AccessToken;

                // ユーザー情報を取得して表示
                var users = await api.Helix.Users.GetUsersAsync();
                var user = users.Users[0];

                UserInfoTextBlock.Text = user.DisplayName; // 名前だけをセット
                LoginButton.Visibility = Visibility.Collapsed; // ログインボタンを非表示に
                UserInfoPanel.Visibility = Visibility.Visible;   // ユーザー情報パネルを表示に
                try
                {
                    // ログインしたユーザーのIDを使ってチャンネルポイントの一覧を取得
                    var rewards = await api.Helix.ChannelPoints.GetCustomRewardAsync(user.Id);

                    // 取得したデータをListViewにセットする
                    RewardsListView.ItemsSource = rewards.Data;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"チャンネルポイントの取得に失敗しました: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ログインに失敗しました: {ex.Message}");
            }
        }

        // ローカルで一時的なHTTPサーバーを立ててリダイレクトを待つヘルパーメソッド
        private async Task<string> ListenForAuthCode()
        {
            var listener = new HttpListener();
            listener.Prefixes.Add(redirectUrl + "/");
            listener.Start();

            var context = await listener.GetContextAsync();
            var request = context.Request;
            var code = request.QueryString.Get("code");

            // ブラウザに簡単なメッセージを返す
            var response = context.Response;
            var buffer = System.Text.Encoding.UTF8.GetBytes("<html><body>認証が完了しました。アプリに戻ってください。</body></html>");
            response.ContentLength64 = buffer.Length;
            var output = response.OutputStream;
            output.Write(buffer, 0, buffer.Length);
            output.Close();
            listener.Stop();

            return code;
        }
    }
}