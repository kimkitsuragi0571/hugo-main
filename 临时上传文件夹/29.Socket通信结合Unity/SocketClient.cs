using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class SocketClient : MonoBehaviour
{
    [Header("服务器配置")]
    public string serverIP = "127.0.0.1";
    public int serverPort = 8080;

    private Socket socket;

    /// <summary>
    /// 绑定到 UI 按钮 OnClick 事件
    /// </summary>
    public async void ConnectAndSend(string message)
    {
        if (socket != null && socket.Connected)
        {
            Debug.LogWarning("已经连接中，请勿重复操作");
            return;
        }

        socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        try
        {
            Debug.Log($"[客户端] 正在连接 {serverIP}:{serverPort}...");

            // 【旧版API】await socket.ConnectAsync(serverIP, serverPort, cts.Token);
            // Unity .NET Standard 2.1 不支持 (string, int, CancellationToken) 重载
            // 也不支持无参 ConnectAsync(string, int)，必须使用 FromAsync 包装 APM
            await Task.Factory.FromAsync(
                socket.BeginConnect(serverIP, serverPort, null, null),
                socket.EndConnect
            ).ConfigureAwait(false);

            Debug.Log("[客户端] ✅ 连接成功！");

            byte[] data = Encoding.UTF8.GetBytes(message + "\n");

            // 【旧版API】await socket.SendAsync(data, SocketFlags.None, cts.Token);
            await Task<int>.Factory.FromAsync(
                socket.BeginSend(data, 0, data.Length, SocketFlags.None, null, null),
                socket.EndSend
            ).ConfigureAwait(false);

            Debug.Log($"[客户端] 📤 已发送: {message}");

            byte[] buffer = new byte[1024];

            // 【旧版API】int len = await socket.ReceiveAsync(buffer, SocketFlags.None, cts.Token);
            int len = await Task<int>.Factory.FromAsync(
                socket.BeginReceive(buffer, 0, buffer.Length, SocketFlags.None, null, null),
                socket.EndReceive
            ).ConfigureAwait(false);

            if (len > 0)
            {
                string reply = Encoding.UTF8.GetString(buffer, 0, len).Trim();
                Debug.Log($"[客户端] 📥 收到回复: {reply}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[客户端] ❌ 错误: {ex.Message}");
        }
        finally
        {
            Cleanup();
        }
    }

    private void Cleanup()
    {
        if (socket != null)
        {
            if (socket.Connected) socket.Shutdown(SocketShutdown.Both);
            socket.Close();
            socket = null;
        }
    }

    void OnDestroy() => Cleanup();
}