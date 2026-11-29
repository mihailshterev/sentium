import { BrainCircuit, Compass, Home, MonitorSmartphone, SlidersHorizontal, UserRound, type LucideIcon } from "lucide-react";
import type { OnboardingStepId } from "../types/onboarding";

export interface StepMeta {
  /** Short label for the stepper. */
  label: string;
  title: string;
  lede: string;
  icon: LucideIcon;
}

export const STEP_META: Record<Exclude<OnboardingStepId, "account">, StepMeta> = {
  profile: {
    label: "Profile",
    title: "Tell Sentium who you are",
    lede: "Your name and picture show on your conversations, timeline and everything you share with the household.",
    icon: UserRound,
  },
  household: {
    label: "Household",
    title: "Set up the household",
    lede: "Defaults for everyone on this installation, and whether others may create an account.",
    icon: Home,
  },
  personal: {
    label: "Your day",
    title: "Make it yours",
    lede: "When your day starts and which time zone you live in. Leave them empty to follow the household.",
    icon: SlidersHorizontal,
  },
  ai: {
    label: "AI readiness",
    title: "Wake the models",
    lede: "Everything runs on this machine. Check that the models are loaded, pick the default one and try it out.",
    icon: BrainCircuit,
  },
  devices: {
    label: "Devices",
    title: "Bring your devices along",
    lede: "Trust this installation's certificate on your phones and laptops, pair a desktop, and choose how the Companion behaves.",
    icon: MonitorSmartphone,
  },
  tour: {
    label: "Tour",
    title: "You're all set",
    lede: "A quick map of where things live. You can replay this welcome from your profile at any time.",
    icon: Compass,
  },
};
