import {
  Archive,
  BrainCircuit,
  ClipboardCheck,
  Globe,
  PartyPopper,
  Rocket,
  ServerCog,
  SlidersHorizontal,
  type LucideIcon,
} from "lucide-react";
import type { WizardStep } from "../state/wizard";

interface StepMeta {
  label: string;
  title: string;
  lede: string;
  icon: LucideIcon;
}

export const STEP_META: Record<WizardStep, StepMeta> = {
  welcome: {
    label: "Check",
    title: "Let's install Sentium",
    lede: "A few questions, then everything builds and starts on this machine. Nothing leaves it: the models, your data and the certificates are all local.",
    icon: ServerCog,
  },
  network: {
    label: "Network",
    title: "How devices reach it",
    lede: "Sentium serves the portal over HTTPS on your home network, with a certificate from its own authority.",
    icon: Globe,
  },
  ai: {
    label: "Models",
    title: "Choose the brain",
    lede: "The chat model runs on this machine through llama.cpp. The first start downloads about 5 GB of model files.",
    icon: BrainCircuit,
  },
  features: {
    label: "Features",
    title: "Optional extras",
    lede: "Voice for the Companion and the code sandbox's tool servers. Each can be changed later by running the installer again.",
    icon: SlidersHorizontal,
  },
  backups: {
    label: "Backups",
    title: "Keep it safe",
    lede: "Every night Sentium writes a verified archive of the database, files and keys. Point it at a NAS share if you have one.",
    icon: Archive,
  },
  review: {
    label: "Review",
    title: "Ready to install",
    lede: "Check the answers. Secrets are generated for you and written to .env next to docker-compose.yml.",
    icon: ClipboardCheck,
  },
  install: {
    label: "Install",
    title: "Building and starting",
    lede: "Docker builds three images and starts the stack. The first run takes a while; you can leave this tab open.",
    icon: Rocket,
  },
  done: {
    label: "Done",
    title: "Sentium is running",
    lede: "Open the portal and claim the installation: the first account becomes its Sovereign.",
    icon: PartyPopper,
  },
};
