import { client } from "@/shared/api/client";
import { pathIn, withQuery } from "@/shared/api/url";
import type { AgentSkill, AgentSkillType, BuiltInSkill, CreateSkillPayload, UpdateSkillPayload } from "../types/skills";
import type { PagedResponse } from "@/shared/types/pagination";

const BASE = "/praxis";
const url = pathIn(BASE);

export const fetchBuiltInSkills = (): Promise<BuiltInSkill[]> => client.get<BuiltInSkill[]>(`${BASE}/skills/built-in`);

export const fetchSkillsPaged = (
  skillType?: AgentSkillType,
  page = 1,
  pageSize = 20,
): Promise<PagedResponse<AgentSkill>> =>
  client.get<PagedResponse<AgentSkill>>(withQuery(`${BASE}/skills`, { page, pageSize, skillType }));

export const createSkill = (payload: CreateSkillPayload): Promise<AgentSkill> =>
  client.post<AgentSkill>(`${BASE}/skills`, payload);

export const updateSkill = (id: string, payload: UpdateSkillPayload): Promise<void> =>
  client.put<void>(url`/skills/${id}`, payload);

export const deleteSkill = (id: string): Promise<void> => client.delete<void>(url`/skills/${id}`);

export const uploadSkillFile = (file: File): Promise<AgentSkill> => {
  const formData = new FormData();
  formData.append("file", file);
  return client.postForm<AgentSkill>(`${BASE}/skills/upload`, formData);
};
