using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;

using Microsoft.EntityFrameworkCore;

namespace ChatRoom.Services
{
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext dbContext;

        public UserService(ApplicationDbContext context)
        {
            this.dbContext = context;
        }

        public async Task<UserFormModel> GetUsersToAddAsync(int chatRoomId)
        {
            Data.ChatRoom room = await this.dbContext.ChatRooms.FindAsync(chatRoomId);
            if (room == null)
            {
                return null;
            }

            List<ChatUser> usersNotInRoom = await this.dbContext.Users
                .Where(u => !this.dbContext.ChatRoomsUsers
                    .Any(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == u.Id))
                .OrderBy(u => u.UserName)
                .ToListAsync();

            return new UserFormModel
            {
                Id = chatRoomId,
                RoomName = room.Name,
                Users = usersNotInRoom,
            };
        }

        public async Task<UserFormModel> GetUsersToRemoveAsync(int chatRoomId)
        {
            Data.ChatRoom room = await this.dbContext.ChatRooms.FindAsync(chatRoomId);
            if (room == null)
            {
                return null;
            }

            // The owner cannot be removed from their own room, so they are not offered.
            List<ChatUser> members = await this.dbContext.ChatRoomsUsers
                .Where(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId != room.OwnerId)
                .Select(cu => cu.ChatUser)
                .OrderBy(u => u.UserName)
                .ToListAsync();

            return new UserFormModel
            {
                Id = chatRoomId,
                RoomName = room.Name,
                Users = members,
            };
        }

        public async Task<MembershipResult> AddUserToRoomAsync(int chatRoomId, string userId, string currentUserId)
        {
            MembershipResult check = await this.ValidateRequestAsync(chatRoomId, userId, currentUserId);
            if (check != MembershipResult.Success)
            {
                return check;
            }

            bool alreadyMember = await this.dbContext.ChatRoomsUsers
                .AnyAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
            if (alreadyMember)
            {
                return MembershipResult.AlreadyMember;
            }

            await this.dbContext.ChatRoomsUsers.AddAsync(new ChatRoomUser
            {
                ChatRoomId = chatRoomId,
                ChatUserId = userId,
            });
            await this.dbContext.SaveChangesAsync();

            return MembershipResult.Success;
        }

        public async Task<MembershipResult> RemoveUserFromRoomAsync(int chatRoomId, string userId, string currentUserId)
        {
            MembershipResult check = await this.ValidateRequestAsync(chatRoomId, userId, currentUserId);
            if (check != MembershipResult.Success)
            {
                return check;
            }

            if (userId == currentUserId)
            {
                return MembershipResult.CannotRemoveOwner;
            }

            ChatRoomUser membership = await this.dbContext.ChatRoomsUsers
                .FirstOrDefaultAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
            if (membership == null)
            {
                return MembershipResult.NotMember;
            }

            this.dbContext.ChatRoomsUsers.Remove(membership);
            await this.dbContext.SaveChangesAsync();

            return MembershipResult.Success;
        }

        /// <summary>
        /// Checks that the room exists, that the current user owns it and that the selected user exists.
        /// </summary>
        private async Task<MembershipResult> ValidateRequestAsync(int chatRoomId, string userId, string currentUserId)
        {
            string ownerId = await this.dbContext.ChatRooms
                .Where(c => c.Id == chatRoomId)
                .Select(c => c.OwnerId)
                .FirstOrDefaultAsync();

            if (ownerId == null)
            {
                return MembershipResult.RoomNotFound;
            }

            if (ownerId != currentUserId)
            {
                return MembershipResult.NotOwner;
            }

            if (string.IsNullOrEmpty(userId) || !await this.dbContext.Users.AnyAsync(u => u.Id == userId))
            {
                return MembershipResult.UserNotFound;
            }

            return MembershipResult.Success;
        }
    }
}
