import { create } from "zustand";

import {
  type HelloVideoCreateRequest,
  helloVideosApi,
  type HelloVideoUpdateRequest,
  type HelloVideoUser,
} from "@/shared/api/helloVideos";

interface HelloVideoState {
  users: HelloVideoUser[];
  isLoading: boolean;
  error: string | null;
  load: () => Promise<void>;
  create: (request: HelloVideoCreateRequest) => Promise<HelloVideoUser>;
  update: (
    id: string,
    request: HelloVideoUpdateRequest
  ) => Promise<HelloVideoUser>;
  remove: (id: string) => Promise<void>;
  test: (id: string) => Promise<string>;
}

const messageOf = (error: unknown): string =>
  error instanceof Error ? error.message : String(error);

/**
 * Состояние таба «Hello video»: список, CRUD и ручной тест.
 */
export const useHelloVideoStore = create<HelloVideoState>((set, get) => ({
  users: [],
  isLoading: false,
  error: null,

  load: async () => {
    set({ isLoading: true, error: null });

    try {
      const users = await helloVideosApi.list();
      set({ users, isLoading: false });
    } catch (error) {
      set({ isLoading: false, error: messageOf(error) });
      throw error;
    }
  },

  create: async request => {
    const created = await helloVideosApi.create(request);
    set({ users: [...get().users, created] });

    return created;
  },

  update: async (id, request) => {
    const updated = await helloVideosApi.update(id, request);
    set({
      users: get().users.map(user => (user.id === id ? updated : user)),
    });

    return updated;
  },

  remove: async id => {
    await helloVideosApi.remove(id);
    set({ users: get().users.filter(user => user.id !== id) });
  },

  test: async id => {
    const result = await helloVideosApi.test(id);

    return result.attemptId;
  },
}));
