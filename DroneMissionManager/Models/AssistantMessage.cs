
using System;

namespace DroneMissionManager.Models
{
    public class AssistantMessage
    {
        public int Id { get; set; }

        public string Role { get; set; } = "user";

        public string Content { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public bool IsError { get; set; }

        // Yanıtın nereden geldiği: veritabanı hesabı veya model yorumu.
        public string Source { get; set; } = "";
    }
}

