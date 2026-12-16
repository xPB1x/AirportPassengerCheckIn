using log4net;

namespace AirportPassengerCheckIn.Logging
{
    public class AppLogger
    {
        private readonly ILog _logger;

        public AppLogger(Type type)
        {
            _logger = LogManager.GetLogger(type);
        }

        public void Info(string method, string message)
        {
            _logger.Info($"{method} - {message}");
        }
        public void Warn(string method, string message)
        {
            _logger.Warn($"{method} - {message}");
        }
        public void Error(string message, Exception? exception)
        {
            if (exception != null)
            {
                _logger.Error(message, exception);
            }
            else
            {
                _logger.Error(message);
            }
        }
    }
}
