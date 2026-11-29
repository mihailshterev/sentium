import "@/app/zod-config";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import "@/assets/fonts/fonts.css";
import "@/app/styles/index.css";
import { SetupApp } from "./setup-app";

const queryClient = new QueryClient({ defaultOptions: { queries: { refetchOnWindowFocus: false } } });

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <SetupApp />
    </QueryClientProvider>
  </StrictMode>,
);
