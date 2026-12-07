+++
title = "Unity 中 Socket 异步通信（服务器 + 客户端，MonoBehaviour）"
date = "2026-12-01T21:00:00+08:00"
draft = false
slug = "unity-socket-async-mono"
categories = ["Unity"]
tags = ["笔记", "Unity", "Socket", "网络编程", "异步"]
+++

把 Socket 服务器和客户端搬进 Unity 的 `MonoBehaviour`，用 `async/await` 跑，代码尽量精简，只保留核心部分。

Unity 用的是 .NET Standard 2.1，它**支持不带 `CancellationToken` 的 Task 版异步方法**（`AcceptAsync()`、`SendAsync(ArraySegment<byte>)`、`ReceiveAsync(ArraySegment<byte>)`、`ConnectAsync(EndPoint)`）；缺的只是 .NET 5+ 才有的**带 token 重载**。所以直接写标准 `await` 就行，不需要 `FromAsync` 包装。

---

## 一、服务器 SocketServer.cs

```csharp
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
        try { await RunAsync(); }
        catch (Exception ex) { Debug.LogError($"[服务器] {ex}"); }
    }

    async Task RunAsync()
    {
        listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Any, 8080));
        listener.Listen(100);
        Debug.Log("[服务器] 监听 0.0.0.0:8080");

        try
        {
            while (isRunning)
            {
                Socket client = await listener.AcceptAsync();
                Debug.Log($"[服务器] 新客户端 {client.RemoteEndPoint}");
                _ = HandleClientAsync(client);
            }
        }
        catch (ObjectDisposedException) { }
        finally
        {
            listener?.Close();
            Debug.Log("[服务器] 已关闭");
        }
    }

    async Task HandleClientAsync(Socket client)
    {
        var buffer = new byte[1024];
        try
        {
            var welcome = Encoding.UTF8.GetBytes("你好！我是 Unity 服务器。\n");
            await client.SendAsync(new ArraySegment<byte>(welcome), SocketFlags.None);

            while (isRunning)
            {
                int len = await client.ReceiveAsync(new ArraySegment<byte>(buffer), SocketFlags.None);
                if (len == 0) break;

                string msg = Encoding.UTF8.GetString(buffer, 0, len).Trim();
                Debug.Log($"[服务器] 收到 {client.RemoteEndPoint}: {msg}");

                var reply = Encoding.UTF8.GetBytes("Unity Server Received\n");
                await client.SendAsync(new ArraySegment<byte>(reply), SocketFlags.None);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[服务器] 客户端断开: {ex.Message}");
        }
        finally
        {
            try { client.Shutdown(SocketShutdown.Both); } catch { }
            client.Close();
        }
    }

    void OnDestroy()
    {
        isRunning = false;
        listener?.Close();
    }
}
```

---

## 二、客户端 SocketClient.cs

```csharp
using System;
using System.Net;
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

    // 绑定到 UI 按钮 OnClick
    public async void ConnectAndSend(string message)
    {
        Cleanup();

        socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        try
        {
            await socket.ConnectAsync(new IPEndPoint(IPAddress.Parse(serverIP), serverPort));
            Debug.Log($"[客户端] 已连接 {serverIP}:{serverPort}");

            var data = Encoding.UTF8.GetBytes(message + "\n");
            await socket.SendAsync(new ArraySegment<byte>(data), SocketFlags.None);

            var buffer = new byte[1024];
            int len = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), SocketFlags.None);
            if (len > 0)
                Debug.Log("[客户端] 收到回复: " + Encoding.UTF8.GetString(buffer, 0, len).Trim());
        }
        catch (Exception ex)
        {
            Debug.LogError($"[客户端] {ex.Message}");
        }
        finally
        {
            Cleanup();
        }
    }

    void Cleanup()
    {
        if (socket == null) return;
        try { if (socket.Connected) socket.Shutdown(SocketShutdown.Both); } catch { }
        socket.Close();
        socket = null;
    }

    void OnDestroy() => Cleanup();
}
```

---

## 三、为什么不用 `FromAsync`

<p style="color:#e11d48;font-weight:600">//Unity 的 .NET Standard 2.1 有 Task 版 AcceptAsync()，缺的只是带 CancellationToken 的重载</p>

在 .NET Standard 2.0/2.1 里，这些「无 token」的 Task 重载一直都有：

| 方法 | 在 .NET Standard 中 |
|---|---|
| `Task<Socket> AcceptAsync()` | ✅ 有 |
| `Task<int> SendAsync(ArraySegment<byte>, SocketFlags)` | ✅ 有 |
| `Task<int> ReceiveAsync(ArraySegment<byte>, SocketFlags)` | ✅ 有 |
| `Task ConnectAsync(EndPoint)` | ✅ 有 |
| `AcceptAsync(CancellationToken)` 等带 token 版本 | ❌ 没有（.NET 5+） |

所以只要**不传 `CancellationToken`**，就可以直接 `await`，不需要 `Task.Factory.FromAsync` 去包装 `BeginAccept/EndAccept`。这样代码短很多，也更接近标准 .NET 写法。

> 代价：不能用 `CancellationToken` 取消。要取消就自己 `Close()` socket，`AcceptAsync/ReceiveAsync` 会抛 `ObjectDisposedException`，用 `catch` 接住即可。

---

## 四、几个细节

**1. `async void Start()` 必须自己兜异常**

`async void` 的异常不会抛给调用方。`Start` 里包了 `try/catch`，`Bind` 失败（端口被占）时能打印出来，而不是变成未处理异常。

**2. `finally` 里的 `Shutdown` 要包起来**

<p style="color:#e11d48;font-weight:600">//client?.Shutdown 在客户端已断开时会抛 SocketException，而 HandleClientAsync 是 fire-and-forget</p>

`client?.Shutdown(...)` 的 `?.` 只防 `null`，防不了「socket 还在、连接已断」。而 `_ = HandleClientAsync(client)` 是丢弃任务，异常会变成未观察的任务异常。所以用 `try { ... } catch { }` 包住。

**3. `IPAddress.Any` 与 `127.0.0.1`**

- `IPAddress.Any`（`0.0.0.0`）：监听所有网卡，同一局域网的其他设备也能连；
- `IPAddress.Parse("127.0.0.1")`：只允许本机连。

**4. 不需要 `ConfigureAwait(false)`**

`await` 默认回到 Unity 的主线程，这样后面调用 `Debug.Log`、操作 `GameObject` 都安全。加了 `ConfigureAwait(false)` 反而会跑到线程池，碰到 Unity 对象就崩。

**5. 客户端是「一次往返」的短连接**

`ConnectAndSend` 在 `finally` 里 `Cleanup()`，发一条、收一条就断开。想要长连接，把 `Cleanup()` 从 `finally` 里挪出去，改成手动断开。

---

## 五、在 Unity 里怎么用

1. 场景里新建一个空物体，挂 **`SocketServer`**；
2. 再新建一个空物体，挂 **`SocketClient`**，填好 `Server IP` / `Server Port`；
3. 客户端的 `ConnectAndSend(string)` 绑定到 **UI 按钮的 OnClick**（Inspector 里传参数字符串）；
4. 点按钮 → 连接 → 发一条 → 收一条 → 自动断开。

---

## 六、小结

| 角色 | 关键代码 |
|------|----------|
| 服务器 | `Bind` → `Listen` → `await AcceptAsync()` → 每客户端独立 `Task` → `await ReceiveAsync` |
| 客户端 | `await ConnectAsync` → `await SendAsync` → `await ReceiveAsync` → `Close` |

| 要点 | 说明 |
|---|---|
| Unity 能用的异步 | 无 token 的 Task 版（`AcceptAsync()` 等），不能用带 `CancellationToken` 的 |
| 异常 | `async void` 自己 catch；fire-and-forget 的任务内部要 catch |
| 线程 | 别加 `ConfigureAwait(false)`，留在主线程 |
| 关闭 | `Shutdown` 可能抛异常，包 `try/catch` |

> 一句话记忆：**Unity 里 Socket 的异步就写标准 `await`，只是别传 `CancellationToken`；剩下的坑都在异常和线程上。**
