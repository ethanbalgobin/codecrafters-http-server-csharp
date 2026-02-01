using System.Net;
using System.Net.Sockets;
using System.IO.Compression;
using System.Text;

string? directoryPath = null;
for (int i = 0; i < args.Length; i++)
{
  if (args[i] == "--directory" && i + 1 < args.Length)
  {
    directoryPath = args[i + 1];
    break;
  }
}

TcpListener server = new TcpListener(IPAddress.Any, 4221);
server.Start();

while (true)
{
  TcpClient client = server.AcceptTcpClient();

  Thread clientThread = new Thread(() => HandleClient(client, directoryPath));
  clientThread.Start();
}

static void HandleClient(TcpClient client, string? directoryPath)
{
  using (client)
  {
    NetworkStream stream = client.GetStream();

    while (true)
    {
      byte[] buffer = new byte[1024];
      int bytesRead = stream.Read(buffer, 0, buffer.Length);

      if (bytesRead == 0) break;

      string request = Encoding.UTF8.GetString(buffer, 0, bytesRead);

      string[] requestLines = request.Split("\r\n");
      string[] requestLineParts = requestLines[0].Split(' ');
      string method = requestLineParts[0];
      string path = requestLineParts[1];

      string acceptEncoding = "";
      string connectionHeader = "";
      
      for (int i = 1; i < requestLines.Length; i++)
      {
        if (requestLines[i].StartsWith("Accept-Encoding: "))
        {
          acceptEncoding = requestLines[i].Substring(17);
        }
        else if (requestLines[i].StartsWith("Connection: "))
        {
          connectionHeader = requestLines[i].Substring(12);
        }
      }

      bool shouldClose = connectionHeader.Equals("close", StringComparison.OrdinalIgnoreCase);
      string connectionResponseHeader = shouldClose ? "Connection: close\r\n" : "";

      string response;
      bool shouldReturn = false;

      if (path == "/")
      {
        response = $"HTTP/1.1 200 OK\r\n{connectionResponseHeader}\r\n";
      }
      else if (path.StartsWith("/echo/"))
      {
        string echoString = path.Substring(6);
        bool supportsGzip = acceptEncoding.Contains("gzip");
        
        if (supportsGzip)
        {
          byte[] uncompressedBytes = Encoding.UTF8.GetBytes(echoString);
          using (MemoryStream compressedStream = new MemoryStream())
          {
            using (GZipStream gZipStream = new GZipStream(compressedStream, CompressionMode.Compress))
            {
              gZipStream.Write(uncompressedBytes, 0, uncompressedBytes.Length);
            }
            byte[] compressedBytes = compressedStream.ToArray();
            int compressedLength = compressedBytes.Length;

            string headers = $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Encoding: gzip\r\n{connectionResponseHeader}Content-Length: {compressedLength}\r\n\r\n";
            byte[] headersBytes = Encoding.UTF8.GetBytes(headers);
            stream.Write(headersBytes, 0, headersBytes.Length);

            stream.Write(compressedBytes, 0, compressedBytes.Length);
            shouldReturn = true;
            response = "";
          }
        }
        else
        {
          int contentLength = echoString.Length;
          response = $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n{connectionResponseHeader}Content-Length: {contentLength}\r\n\r\n{echoString}";
        }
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
        response = $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n{connectionResponseHeader}Content-Length: {contentLength}\r\n\r\n{userAgent}";
      }
      else if (path.StartsWith("/files/"))
      {
        string filename = path.Substring(7); 
        string filePath = Path.Combine(directoryPath ?? "", filename);

        if (method == "POST")
        {
          int bodyStart = request.IndexOf("\r\n\r\n") + 4;
          string body = request.Substring(bodyStart);
          
          File.WriteAllText(filePath, body);
          
          response = $"HTTP/1.1 201 Created\r\n{connectionResponseHeader}\r\n";
        }
        else if (method == "GET")
        {
          if (File.Exists(filePath))
          {
            byte[] fileContents = File.ReadAllBytes(filePath);
            int contentLength = fileContents.Length;
            
            string headers = $"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\n{connectionResponseHeader}Content-Length: {contentLength}\r\n\r\n";
            byte[] headersBytes = Encoding.UTF8.GetBytes(headers);
            
            stream.Write(headersBytes, 0, headersBytes.Length);
            stream.Write(fileContents, 0, fileContents.Length);
            shouldReturn = true;
            response = "";
          }
          else
          {
            response = $"HTTP/1.1 404 Not Found\r\n{connectionResponseHeader}\r\n";
          }
        }
        else
        {
          response = $"HTTP/1.1 404 Not Found\r\n{connectionResponseHeader}\r\n";
        }
      }
      else
      {
        response = $"HTTP/1.1 404 Not Found\r\n{connectionResponseHeader}\r\n";
      }

      if (!shouldReturn && response != "")
      {
        byte[] responseBytes = Encoding.UTF8.GetBytes(response);
        stream.Write(responseBytes, 0, responseBytes.Length);
      }

      if (shouldClose)
        break;
    }
  }
}