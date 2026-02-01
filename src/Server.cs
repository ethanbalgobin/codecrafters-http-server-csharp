using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Text;


TcpListener server = new TcpListener(IPAddress.Any, 4221);
server.Start();

while (true)
{
  TcpClient client = server.AcceptTcpClient();

  Thread clientThread = new Thread(() => HandleClient(client));
  clientThread.Start();

}
  
static void HandleClient(TcpClient client)
{
  using (client)
  {
    NetworkStream stream = client.GetStream();

    byte[] buffer = new byte[1024];
    int bytesRead = stream.Read(buffer, 0, buffer.Length);
    string request = Encoding.UTF8.GetString(buffer, 0, bytesRead);

    string[] requestLines = request.Split("\r\n");
    string[] requestLineParts = requestLines[0].Split(' ');
    string path = requestLineParts[1];

    string response;
    if (path == "/")
    {
      response = "HTTP/1.1 200 OK\r\n\r\n";
    }
    else if (path.StartsWith("/echo/"))
    {
      string echoString = path.Substring(6);
      int contentLength = echoString.Length;

      response = $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {contentLength}\r\n\r\n{echoString}";
    }
    else if (path.StartsWith("/user-agent"))
    {
      string userAgent = "";

      for (int i = 1; i < requestLines.Length; i++)
      {
        if (requestLines[i].StartsWith("User-Agent: "))
        {
          userAgent = requestLines[i].Substring(12);
          break;
        }
      }

      int contentLength = userAgent.Length;
      response = $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {contentLength}\r\n\r\n{userAgent}";
    }
    else
    {
      response = "HTTP/1.1 404 Not Found\r\n\r\n";
    }

    byte[] responseBytes = Encoding.UTF8.GetBytes(response);
    stream.Write(responseBytes, 0, responseBytes.Length);
  }
}