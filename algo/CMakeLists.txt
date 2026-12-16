cmake_minimum_required(VERSION 3.20)
project(KutuphaneAlgo C)
set(CMAKE_C_STANDARD 11)

set(SOURCES src/common.c src/catalog.c src/search.c src/sort.c
            src/editdist.c src/schedule.c src/benchmark.c src/api.c)

add_library(algo SHARED ${SOURCES})
target_include_directories(algo PRIVATE include)
set_target_properties(algo PROPERTIES PREFIX "")   # libalgo.dll degil algo.dll
target_link_options(algo PRIVATE -static-libgcc -static)

add_executable(console_test test/console_main.c ${SOURCES})
target_include_directories(console_test PRIVATE include)

add_executable(gen_data tools/gen_data.c)
