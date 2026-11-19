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