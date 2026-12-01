import { client } from "@/shared/api/client";
import { pathIn, withQuery } from "@/shared/api/url";
import type {
  KnowledgeMapNodeContent,
  KnowledgeMapResponse,
  KnowledgeMapSearchResponse,
} from "../types/knowledge-map";

const BASE = "/codex";
const url = pathIn(BASE);

export const fetchKnowledgeMapNodes = (limit = 300, collection?: string): Promise<KnowledgeMapResponse> =>
  client.get<KnowledgeMapResponse>(withQuery(`${BASE}/knowledge-map/nodes`, { limit, collection }));

export const fetchKnowledgeMapNodeContent = (collection: string, id: string): Promise<KnowledgeMapNodeContent> =>
  client.get<KnowledgeMapNodeContent>(url`/knowledge-map/nodes/${collection}/${id}`);

export const searchKnowledgeMap = (query: string, topK = 20): Promise<KnowledgeMapSearchResponse> =>
  client.post<KnowledgeMapSearchResponse>(`${BASE}/knowledge-map/search`, { query, topK });
