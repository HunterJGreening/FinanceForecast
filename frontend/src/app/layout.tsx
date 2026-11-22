import type { Metadata, Viewport } from "next";
import "@fontsource/outfit/400.css";
import "@fontsource/outfit/500.css";
import "@fontsource/outfit/600.css";
import "@fontsource/outfit/700.css";
import "@fontsource/ibm-plex-sans/400.css";
import "@fontsource/ibm-plex-sans/500.css";
import "@fontsource/ibm-plex-sans/600.css";
import { AuthProvider } from "@/components/auth-provider";
import { ShellRouter } from "@/components/shell-router";
import "./globals.css";

export const metadata: Metadata = {
  title: "Dynamic Forecast Hub",
  description: "Cash forecasting from AR/AP review — clear, evidence-backed planning.",
  appleWebApp: {
    capable: true,
    title: "Forecast Hub",
    statusBarStyle: "default",
  },
  formatDetection: {
    telephone: false,
  },
};

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
  themeColor: "#ffffff",
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en">
      <head>
        <link
          href="https://api.fontshare.com/v2/css?f[]=satoshi@400,500,600,700&display=swap"
          rel="stylesheet"
        />
      </head>
      <body className="font-sans antialiased">
        <AuthProvider>
          <ShellRouter>{children}</ShellRouter>
        </AuthProvider>
      </body>
    </html>
  );
}
