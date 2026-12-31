<template>
  <v-app>
    <router-view v-slot="{ Component }">
      <transition name="door" mode="out-in">
        <component :is="Component" />
      </transition>
    </router-view>
  </v-app>
</template>
