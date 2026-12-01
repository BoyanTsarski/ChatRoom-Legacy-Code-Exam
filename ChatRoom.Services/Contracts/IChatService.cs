using System.Threading.Tasks;

using ChatRoom.Services.Models.ChatRoom;

namespace ChatRoom.Services.Contracts
{
    public interface IChatService
    {
        Task<bool> ExistsAsync(int chatRoomId);

        Task<bool> IsMemberAsync(int chatRoomId, string userId);

        Task<ChatRoomModel> GetChatRoomAsync(int chatRoomId);

        Task<ChatRoomViewModel> GetChatDetailsAsync(int chatRoomId, string currentUserId);

        Task<int> SaveChatRoomAsync(string name, string ownerId);

        Task<bool> EditChatRoomAsync(int chatRoomId, string name);

        Task<bool> DeleteChatRoomAsync(int chatRoomId);
    }
}
