+++
title = "Socket 实现多客户端多消息异步完整通信（Server + Client）"
date = "2026-11-18T14:00:00+08:00"
draft = false
slug = "socket-async-multi-client-server"
categories = [".NET开发"]
tags = ["笔记", "Dotnet", "Socket", "网络编程", "异步", "TCP"]
+++

上一篇 Socket 是「一对一、发一条消息就结束」的最小示例；这篇是完整版，补齐了三件事：

- **多客户端**：服务器能同时接入多个客户端，互不干扰；
- **多消息**：每个客户端连接后可以持续发多条消息，不是发一条就断；
- **全异步**：`AcceptAsync` / `ReceiveAsync` / `SendAsync`，全程不阻塞线程。

代码分成两个独立的控制台程序：`Server.cs` 和 `Client.cs`。

---

## 一、服务器 Server.cs

```csharp
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    // 标记服务器是否正在运行
    private static bool isRunning = true;

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== 异步Socket服务器启动 ===");

        // 启动服务器（不阻塞Main方法）
        _ = SocketServerAsync();

        // 主线程保持存活，等待用户输入 "quit" 退出
        while (isRunning)
        {
            string input = Console.ReadLine();
            if (input?.ToLower() == "quit")
            {
                isRunning = false;
                Console.WriteLine("服务器正在关闭...");
            }
        }
    }

    //服务器代码
    static async Task SocketServerAsync()
    {
        //1.创建socket套接字
        Socket socketTcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        try
        {
            //2.Socket和IP端口对象绑定
            IPEndPoint ipEndPoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 8080);
            socketTcp.Bind(ipEndPoint);

            //3.用Listen方法监听(总之就是避免OS拒绝客户端连接)
            socketTcp.Listen(100);
            Console.WriteLine($"[系统] 服务器已就绪，监听 127.0.0.1:8080");
            Console.WriteLine("[系统] 输入 'quit' 停止服务器\n");

            //4.【关键】循环接受连接，每次Accept都是非阻塞的
            while (isRunning)
            {
                try
                {
                    //AcceptAsync不会阻塞主线程,当有客户端访问时,跳转回来返回socketConnect对象
                    //每次调用Accept只会接入一个客户端:客户端连接->Accept返回对象->语句结束没法继续检测
                    Socket socketConnect = await socketTcp.AcceptAsync();
                    Console.WriteLine($"[接入] 新客户端连接: {socketConnect.RemoteEndPoint}");

                    //5.【核心方法】为每个客户端开启独立Task处理通信,让服务器和多个客户端聊天互不干扰
                    _ = HandleClientAsync(socketConnect);
                }
                catch (ObjectDisposedException)
                {
                    // 服务器关闭时AcceptAsync会抛此异常，正常退出
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[错误] 接受连接失败: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[致命] 服务器启动失败: {ex.Message}");
        }
        finally
        {
            //注意关闭的是socketTcp这个前台
            socketTcp.Close();
            Console.WriteLine("[系统] 服务器已完全关闭");
        }
    }
  //依旧属于服务器端的代码
  //因为main静态方法,所以这里static没啥可说的
    static async Task HandleClientAsync(Socket socketConnect)
    {
        //只是个接收数据的数组
        byte[] result = new byte[1024];

        try
        {
            //Send返回确认,当有客户端连接8080端口时给它发送
            string welcome = $"你好！我是异步服务器。你的地址: {socketConnect.RemoteEndPoint}\n";
            //消息发送有延迟,所以这里有必要使用Async
            //消息开始发送的时候系统挂起,发送完毕的时候回来执行下一句
            //(期间由操作系统内核和网络硬件在后台传输)
            await socketConnect.SendAsync(Encoding.UTF8.GetBytes(welcome));

            //循环接收该客户端的消息(让服务器能持续接收同一客户端的多条消息)
            //int len = socketConnect.Receive(result);这里只返回一次就跑下一句去了
            while (isRunning)
            {
                //ReceiveAsync 非阻塞等待数据,传入result用于接收收到byte
                int len = await socketConnect.ReceiveAsync(result);
                //长度为0表示客户端正常断开(TCP规定len==0代表优雅关闭)
                if (len == 0)
                {
                    Console.WriteLine($"[离开] 客户端 {socketConnect.RemoteEndPoint} 已断开");
                    break;
                }
                string msg = Encoding.UTF8.GetString(result, 0, len);
                //Trim只是去掉string中的空白字符,包括空格、换行符 \n、回车符 \r、制表符 \t
                Console.WriteLine($"[收到] [{socketConnect.RemoteEndPoint}]: {msg.Trim()}");
                //回复客户端
                await socketConnect.SendAsync(Encoding.UTF8.GetBytes("服务器已收到\n"));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[异常] 与 {socketConnect.RemoteEndPoint} 通信出错: {ex.Message}");
        }
        finally
        {
            //6.Shutdown释放连接
            socketConnect.Shutdown(SocketShutdown.Both);

            //7.关闭Socket套接字
            socketConnect.Close();
        }
    }
}
```

---

## 二、客户端 Client.cs

```csharp
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== 异步Socket客户端启动 ===");

        //1.创建socket套接字
        Socket socketTcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        try
        {
            //2.连接指定服务器的IP地址和端口
            IPEndPoint ipEndPoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 8080);

            //ConnectAsync非阻塞等待连接建立,避免卡死主线程
            await socketTcp.ConnectAsync(ipEndPoint);
            Console.WriteLine("[系统] 已成功连接到服务器 127.0.0.1:8080\n");

            //3.接收服务器发来的欢迎消息
            byte[] result = new byte[1024];
            int len = await socketTcp.ReceiveAsync(result);
            string welcomeMsg = Encoding.UTF8.GetString(result, 0, len);
            Console.WriteLine($"[收到] {welcomeMsg.Trim()}");

            //4.循环发送消息给服务器(模拟持续通信)
            while (true)
            {
                Console.Write("[输入] 请输入要发送的消息(输入quit退出): ");
                string input = Console.ReadLine();

                //输入quit时主动断开连接
                if (input?.ToLower() == "quit")
                {
                    Console.WriteLine("[系统] 正在断开与服务器的连接...");
                    break;
                }

                //防止用户发送空消息,检测到就跳过这次循环
                if (string.IsNullOrWhiteSpace(input)) continue;

                //SendAsync非阻塞发送数据,发送期间不占用主线程
                //如果这个写在continue会导致消息错位,永久阻塞,协议崩溃
                await socketTcp.SendAsync(Encoding.UTF8.GetBytes(input + "\n"));
                Console.WriteLine("[发送] 消息已发出，等待服务器回复...\n");

                //ReceiveAsync非阻塞等待服务器回复
                len = await socketTcp.ReceiveAsync(result);

                //长度为0表示服务器端已关闭连接
                if (len == 0)
                {
                    Console.WriteLine("[异常] 服务器已断开连接");
                    break;
                }

                string reply = Encoding.UTF8.GetString(result, 0, len);
                Console.WriteLine($"[收到] {reply.Trim()}\n");
            }
        }
        catch (SocketException ex)
        {
            //10061代表目标计算机积极拒绝连接(服务器未启动或端口错误)
            if (ex.ErrorCode == 10061)
                Console.WriteLine("[错误] 无法连接到服务器，请确认服务器已启动且端口为8080");
            else
                Console.WriteLine($"[错误] 连接失败: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[异常] 客户端运行出错: {ex.Message}");
        }
        finally
        {
            //5.释放连接资源
            socketTcp.Shutdown(SocketShutdown.Both);
            socketTcp.Close();
            Console.WriteLine("[系统] 客户端已完全关闭");
        }
    }
}
```

---

## 三、多客户端：`AcceptAsync` + 每个客户端一个 `Task`

要同时服务多个客户端，关键在于服务器的那层 **`while` 循环**：

```csharp
while (isRunning)
{
    Socket socketConnect = await socketTcp.AcceptAsync();   // 等下一个客户端
    _ = HandleClientAsync(socketConnect);                   // 丢给独立 Task
}
```

<p style="color:#e11d48;font-weight:600">//AcceptAsync不会阻塞主线程,当有客户端访问时,跳转回来返回socketConnect对象</p>

<p style="color:#e11d48;font-weight:600">//每次调用Accept只会接入一个客户端:客户端连接->Accept返回对象->语句结束没法继续检测</p>

也就是说：

- `AcceptAsync` 一次**只接入一个**客户端，返回后这条语句就结束了；
- 想接入第二个，必须**回到循环里再 `AcceptAsync` 一次**——这就是 `while` 的意义；
- `await` 期间主线程是空闲的（不阻塞），所以 `Main` 里还能继续读控制台输入、其他客户端也能同时连进来。

<p style="color:#e11d48;font-weight:600">//5.【核心方法】为每个客户端开启独立Task处理通信,让服务器和多个客户端聊天互不干扰</p>

`HandleClientAsync(socketConnect)` 用 `_ =` 直接启动、不 `await`，意味着：

- 主循环**立刻**回去接下一个客户端；
- 每个客户端的收发在各自的 `Task` 里跑，互不阻塞；
- 谁先断开只影响自己，不会拖累其他人。

---

## 四、多消息：循环 `ReceiveAsync`

一个客户端连上之后，`HandleClientAsync` 里还有一层 `while`：

```csharp
while (isRunning)
{
    int len = await socketConnect.ReceiveAsync(result);
    if (len == 0) break;          // 客户端断开
    ...处理消息、回复...
}
```

- 如果不写这层循环、只 `Receive` 一次，那就是「发一条就结束」；
- 循环之后，同一个客户端可以**一直发**，服务器一直收、一直回。

<p style="color:#e11d48;font-weight:600">//长度为0表示客户端正常断开(TCP规定len==0代表优雅关闭)</p>

`ReceiveAsync` 返回 **0** 不是「收到空消息」，而是 **对端已经优雅关闭连接**（TCP 的 FIN）。所以 `len == 0` 要 `break` 出循环，然后走 `finally` 里的 `Shutdown` / `Close` 收尾。

---

## 五、异步的意义：为什么全用 `Async` 方法

| 同步写法 | 异步写法 | 区别 |
|----------|----------|------|
| `Accept()` | `AcceptAsync()` | 等连接时不占线程 |
| `Receive()` | `ReceiveAsync()` | 等数据时不占线程 |
| `Send()` | `SendAsync()` | 发数据时不占线程 |
| `Connect()` | `ConnectAsync()` | 连服务器时不占线程 |

- 同步方法在等待时会**阻塞当前线程**（`Accept` 甚至会把整个程序卡住）；
- 异步方法在等待期间把线程让出来，由操作系统内核/网卡在后台完成，完成后继续执行下一句；
- 对服务器尤其重要：如果用同步 `Accept`，一个客户端没发数据，整个服务器就卡死在那，别的客户端连都连不进来。

> 一个细节：服务器 `Main` 里先 `_ = SocketServerAsync();` 把服务器扔到后台跑，主线程继续 `Console.ReadLine()` 等 `quit`——这样「服务器在听」和「控制台能输入」互不阻塞。

---

## 六、客户端：发送和接收必须配对

客户端的主循环是「发一条 → 收一条」：

```csharp
if (string.IsNullOrWhiteSpace(input)) continue;   // 空消息直接跳过

await socketTcp.SendAsync(...);                    // 先发
len = await socketTcp.ReceiveAsync(result);        // 再收
```

<p style="color:#e11d48;font-weight:600">//如果这个写在continue会导致消息错位,永久阻塞,协议崩溃</p>

为什么 `continue` 的位置很关键：

- 服务端是「收到一条 → 回一条」的**一问一答**协议；
- 如果客户端发了消息却不收回复（比如在发送前就 `continue` 掉），服务端的回复就会堆在缓冲区；
- 下一次客户端再收，读到的就是**上一条的旧回复**，两边节奏彻底错位，最后互相等待 → 永久阻塞。

所以：**发和收必须成对出现**，跳过发送就不要再单独跳过一次接收。

---

## 七、运行方式

1. 先启动**服务端**，看到 `服务器已就绪，监听 127.0.0.1:8080`；
2. 再启动**多个客户端**，每个都会收到欢迎消息；
3. 任意客户端发消息，服务端控制台都会打印 `[收到] [地址]: 内容`，并回复「服务器已收到」；
4. 客户端输入 `quit` 正常断开；服务端输入 `quit` 关闭整个服务器。

> 先起服务端、后起客户端。反过来客户端会拿到 `10061`（连接被拒绝），代码里已经单独提示了。

---

## 八、小结

| 需求 | 关键写法 |
|------|----------|
| 接多个客户端 | `while` 里反复 `await AcceptAsync()` |
| 客户端之间互不干扰 | 每个连接 `_ = HandleClientAsync(socketConnect)` 独立 Task |
| 一个客户端发多条 | `HandleClientAsync` 里 `while` 循环 `await ReceiveAsync()` |
| 检测客户端断开 | `ReceiveAsync` 返回 `len == 0` |
| 不卡线程 | 全部用 `Async` 版本（Accept/Receive/Send/Connect） |
| 服务端能输命令 | `Main` 里 `_ = SocketServerAsync()`，主线程留给控制台 |

> 一句话记忆：**外层 `while` 接人，内层 `while` 收信，每个连接一个 `Task`，`len==0` 就是对方走了。**
