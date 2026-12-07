using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class SocketServer : MonoBehaviour
{
    private Socket listener;
    private bool isRunning = true;

    async void Start()
    {
        Debug.Log("=== Unity 异步服务器启动 ===");
        await StartListeningAsync();
    }

    async Task StartListeningAsync()
    {
        listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            listener.Bind(new IPEndPoint(IPAddress.Any, 8080));
            listener.Listen(100);
            Debug.Log("[系统] 服务器已就绪，监听 *:8080");

            while (isRunning)
            {
                try
                {
                    // 【旧版API】Socket client = await listener.AcceptAsync(token);
                    // Unity .NET Standard 2.1 不支持带 CancellationToken 的 AcceptAsync
                    Socket client = await Task<Socket>.Factory.FromAsync(
                        listener.BeginAccept(null, null),
                        listener.EndAccept
                    ).ConfigureAwait(false);

                    Debug.Log($"[接入] 新客户端: {client.RemoteEndPoint}");
                    _ = HandleClientAsync(client);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { Debug.LogError($"[错误] {ex.Message}"); }
            }
        }
        finally
        {
            listener?.Close();
            Debug.Log("[系统] 服务器已关闭");
        }
    }

    async Task HandleClientAsync(Socket client)
    {
        byte[] buffer = new byte[1024];
        try
        {
            string welcome = "你好！我是 Unity 服务器。\n";
            byte[] welcomeBytes = Encoding.UTF8.GetBytes(welcome);

            // 【旧版API】await client.SendAsync(welcomeBytes, SocketFlags.None, token);
            // Unity 不支持带 CancellationToken 的 SendAsync 重载
            await Task<int>.Factory.FromAsync(
                client.BeginSend(welcomeBytes, 0, welcomeBytes.Length, SocketFlags.None, null, null),
                client.EndSend
            ).ConfigureAwait(false);

            while (isRunning)
            {
                // 【旧版API】int len = await client.ReceiveAsync(buffer, SocketFlags.None, token);
                // Unity 不支持带 CancellationToken 的 ReceiveAsync 重载
                int len = await Task<int>.Factory.FromAsync(
                    client.BeginReceive(buffer, 0, buffer.Length, SocketFlags.None, null, null),
                    client.EndReceive
                ).ConfigureAwait(false);

                if (len == 0) break;

                string msg = Encoding.UTF8.GetString(buffer, 0, len).Trim();
                Debug.Log($"[收到] [{client.RemoteEndPoint}]: {msg}");

                byte[] replyBytes = Encoding.UTF8.GetBytes("Unity Server Received\n");
                // 【旧版API】await client.SendAsync(replyBytes, SocketFlags.None, token);
                await Task<int>.Factory.FromAsync(
                    client.BeginSend(replyBytes, 0, replyBytes.Length, SocketFlags.None, null, null),
                    client.EndSend
                ).ConfigureAwait(false);
            }
        }
        catch (Exception ex) { Debug.LogError($"[异常] {ex.Message}"); }
        finally
        {
            client?.Shutdown(SocketShutdown.Both);
            client?.Close();
        }
    }

    void OnDestroy()
    {
        isRunning = false;
        listener?.Close();
        Debug.Log("[系统] 资源已清理");
    }
}