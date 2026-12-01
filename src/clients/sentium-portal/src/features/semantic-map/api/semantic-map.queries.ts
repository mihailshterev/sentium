import { queryOptions } from "@tanstack/react-query";
import { fetchKnowledgeMapNodeContent, fetchKnowledgeMapNodes } from "./semantic-map.service";

export const knowledgeMapKeys = {
  all: ["knowledge-map"] as const,
  nodes: (limit: number) => [...knowledgeMapKeys.all, "nodes", limit] as const,
  content: (collection: string, id: string) => [...knowledgeMapKeys.all, "content", collection, id] as const,
};

export const knowledgeMapQueries = {
  nodes: (limit: number) =>
    queryOptions({ queryKey: knowledgeMapKeys.nodes(limit), queryFn: () => fetchKnowledgeMapNodes(limit) }),
  content: (collection: string, id: string) =>
    queryOptions({
      queryKey: knowledgeMapKeys.content(collection, id),
      queryFn: () => fetchKnowledgeMapNodeContent(collection, id),
      staleTime: 5 * 60_000,
    }),
};
