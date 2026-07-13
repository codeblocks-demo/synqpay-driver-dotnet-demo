using System;
using SynqpayDriver;

namespace SynqpayDemo
{
    internal static class Program
    {
        private const string SerialNumber = "244RKR528647";
        private const string Endpoint = "10.100.102.200";
        private const string ApiKey = "123456";
        private const TransportType Transport = TransportType.TCP;

        /*
         * Required only for SSL transports.
         *      
         * private const string RootCaPath = @"C:\opt\SynqpayRootCA.crt.pem";
         */
        private const string RootCaPath = null;

        private static readonly Random Random = new Random();

        private static void Main(string[] args)
        {
            SynqpayClient.SetLogCallback((level, message) =>
            {
                Console.WriteLine($"[LOG] {level}: {message}");
            });

            SynqpayClient? client = null;

            try
            {
                client = BuildClient();

                client.Start();

                Console.WriteLine("Connecting the client...");
                client.Connect();

                RunCommandLoop(client);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Unexpected error: {exception.Message}");
            }
            finally
            {
                if (client != null)
                {
                    ShutdownClient(client: client);
                }
            }
        }

        private static SynqpayClient BuildClient()
        {
            var builder = new SynqpayClient.Builder(Transport)
                .SetEndpoint(Endpoint)
                .SetApiKey(ApiKey)
                .SetConnectionStateCallback(status =>
                {
                    switch (status)
                    {
                        case ConnectionStatus.Connected:
                            Console.WriteLine("Connected to the server.");
                            break;

                        case ConnectionStatus.Disconnected:
                            Console.WriteLine("Disconnected from the server.");
                            break;

                        case ConnectionStatus.ConnectError:
                            Console.WriteLine("Connection error.");
                            break;

                        case ConnectionStatus.AuthorizationError:
                            Console.WriteLine("Authorization error.");
                            break;

                        default:
                            Console.WriteLine($"Connection state changed: {status}");
                            break;
                    }
                })
                .SetNotificationCallback(notification =>
                {
                    Console.WriteLine($"Received notification: {notification}");
                });

            if (Transport == TransportType.SSL)
            {
                if (string.IsNullOrWhiteSpace(RootCaPath))
                {
                    throw new InvalidOperationException(
                        $"Transport {Transport} requires a root CA certificate path.");
                }

                builder.SetRootCAPath(RootCaPath);
            }

            return builder.Build();
        }

        private static void RunCommandLoop(SynqpayClient client)
        {
            string lastReferenceId = string.Empty;

            PrintCommands();

            while (true)
            {
                Console.Write("> ");

                string input = Console.ReadLine();

                if (input == null)
                {
                    Console.WriteLine();
                    Console.WriteLine("Input stream closed.");
                    return;
                }

                input = input.Trim();

                if (input.Length == 0)
                {
                    continue;
                }

                switch (char.ToLowerInvariant(input[0]))
                {
                    case '1':
                        lastReferenceId = Random.Next(1_000_000).ToString();

                        SendRequest(
                            client,
                            CreateTransactionRequest(lastReferenceId));

                        break;

                    case '2':
                        if (string.IsNullOrWhiteSpace(lastReferenceId))
                        {
                            Console.WriteLine(
                                "No transaction has been started yet.");
                            break;
                        }

                        SendRequest(
                            client,
                            CreateCancelRequest(lastReferenceId));

                        break;

                    case '0':
                        PairAndAuthenticate(client);
                        break;

                    case 'q':
                        Console.WriteLine("Quitting...");
                        return;

                    case 'h':
                        PrintCommands();
                        break;

                    default:
                        Console.WriteLine(
                            "Invalid command. Press 'h' to show the available commands.");
                        break;
                }
            }
        }

        private static void PairAndAuthenticate(SynqpayClient client)
        {
            SendRequest(
                client,
                CreatePairRequest(SerialNumber));

            Console.Write("Enter OTP: ");

            string otp = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(otp))
            {
                Console.WriteLine("Authentication cancelled: OTP was not entered.");
                return;
            }

            SendRequest(
                client,
                CreateAuthenticateRequest(otp.Trim()));
        }

        private static void SendRequest(
            SynqpayClient client,
            string request)
        {
            Console.WriteLine($"> {request}");

            int result = client.SendRequest(request, response =>
            {
                Console.WriteLine($"< {response}");
            });

            if (result != 0)
            {
                Console.Error.WriteLine(
                    $"SendRequest returned error {result}: " +
                    client.GetErrorMessage(result));
            }
        }

        private static void ShutdownClient(SynqpayClient client)
        {
            if (client == null)
            {
                return;
            }

            try
            {
                client.Disconnect();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to disconnect the client: {exception.Message}");
            }

            try
            {
                client.Stop();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to stop the client: {exception.Message}");
            }

            try
            {
                client.Destroy();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Failed to destroy the client: {exception.Message}");
            }
        }

        private static void PrintCommands()
        {
            Console.WriteLine();
            Console.WriteLine("Available commands:");
            Console.WriteLine("  1 - Start a transaction");
            Console.WriteLine("  2 - Cancel the last transaction");
            Console.WriteLine("  0 - Pair and authenticate");
            Console.WriteLine("  h - Show commands");
            Console.WriteLine("  q - Quit");
            Console.WriteLine();
        }

        private static string CreatePairRequest(string serialNumber)
        {
            return "{\"jsonrpc\":\"2.0\",\"method\":\"pair\",\"params\":{" +
                   "\"serialNumber\":\"" + EscapeJson(serialNumber) + "\"" +
                   "},\"id\":\"1\"}";
        }

        private static string CreateTransactionRequest(string referenceId)
        {
            return "{\"jsonrpc\":\"2.0\",\"method\":\"startTransaction\",\"params\":{" +
                   "\"paymentMethod\":\"CREDIT_CARD\"," +
                   "\"transactionType\":\"SALE\"," +
                   "\"referenceId\":\"" + EscapeJson(referenceId) + "\"," +
                   "\"amount\":1000," +
                   "\"currency\":376," +
                   "\"dealId\":\"123-_Aa\"," +
                   "\"creditTerms\":\"REGULAR\"," +
                   "\"notifyUpdate\":false," +
                   "\"notifyReferral\":false," +
                   "\"notifyEvents\":true" +
                   "},\"id\":\"2\"}";
        }

        private static string CreateCancelRequest(string referenceId)
        {
            return "{\"jsonrpc\":\"2.0\",\"method\":\"cancel\",\"params\":{" +
                   "\"referenceId\":\"" + EscapeJson(referenceId) + "\"" +
                   "},\"id\":\"3\"}";
        }

        private static string CreateAuthenticateRequest(string otp)
        {
            return "{\"jsonrpc\":\"2.0\",\"method\":\"authenticate\",\"params\":{" +
                   "\"otp\":\"" + EscapeJson(otp) + "\"" +
                   "},\"id\":\"4\"}";
        }

        private static string EscapeJson(string value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
        }
    }
}