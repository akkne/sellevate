import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  output: "standalone",
  async redirects() {
    return [{ source: "/friends/:path*", destination: "/tree", permanent: false }];
  },
};

export default nextConfig;
