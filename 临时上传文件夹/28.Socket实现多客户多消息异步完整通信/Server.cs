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